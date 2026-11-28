using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that browses every material of the game's models, to pick one to add to the open model.</summary>
/// <remarks>
/// Three columns. On the left the textures the material is wanted to take (see <see cref="SamplerMatrix"/>), which are kept until another game's materials are shown, and under them the models, each with how many materials are left under it. In the middle is the list of materials and the model each is in; the ones the selected objects cannot feed are dimmed. On the right is a picture of the
/// picked material drawn by the game's renderer on the model it is from (made in the background, so moving through the list never waits), then its textures, vertex data and options, the vertex data marked against what the selected
/// objects have, and the button to add it, which also puts it on the object it is for.
/// Above the button is only what needs saying: why the object cannot take the material, what it would gain, or that the name is in use. What is typed narrows the list (see <see cref="MaterialSearch"/>): words match the material's name, its model and its shader; <c>@Link</c> looks in model names only. Only the materials the model can
/// draw are listed until that is turned off. The whole list is kept and only the rows in view are drawn.
/// </remarks>
public sealed class AddMaterialPicker(StudioState state, FrameImage images)
{
    private const string Title = "Add Material";
    private const float RowHeight = 24f, FacetRow = 22f, DetailWidth = 360f, FacetWidth = 250f, FooterGap = 8f, AddHeight = 28f;
    private static readonly Vector4 Good = Theme.Hex(0x8fcf9a), Bad = Theme.Hex(0xe58b8b);

    private readonly SamplerFilter _textures = new();
    private readonly SamplerMatrix _matrix = new();
    private string _filter = "";
    private string _lastQuery = "\0", _lastTextures = "";
    private bool _wantOpen, _onlyCompatible = true, _lastOnly = true;
    private MaterialCatalogue? _searched;
    private MaterialSearch? _search;
    private IReadOnlyList<MaterialMatch> _base = [];
    private List<MaterialMatch> _matches = [];
    private List<(string Name, int Count)> _modelFacets = [];
    private string? _modelFacet, _lastAttributesKey;
    private string _lastModel = "\0";
    private int _picked = -1, _target = -1;
    private bool _previewOnTarget;
    private string _newName = "";

    public void Open()
    {
        _wantOpen = true;
        _picked = -1;
        _lastQuery = "\0";
        _onlyCompatible = true;
        _modelFacet = null;
        _target = -1;
    }

    public void Draw()
    {
        if (_wantOpen)
        {
            ImGui.OpenPopup(Title);
            _wantOpen = false;
        }

        Vector2 display = ImGui.GetIO().DisplaySize;
        ImGui.SetNextWindowSize(new Vector2(Flow.Window(1240, display.X), Flow.Window(720, display.Y)), ImGuiCond.Appearing);
        ImGui.SetNextWindowSizeConstraints(new Vector2(Flow.Window(900, display.X), Flow.Window(480, display.Y)), new Vector2(float.MaxValue));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14, 12));
        bool open = true;
        if (!ImGui.BeginPopupModal(Title, ref open))
        {
            ImGui.PopStyleVar();
            return;
        }

        if (state.Document is not { } document)
        {
            ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
            ImGui.PopStyleVar();
            return;
        }

        if (state.Catalogue is not { } catalogue)
        {
            Waiting();
        }
        else
        {
            if (!ReferenceEquals(_searched, catalogue))
            {
                _searched = catalogue;
                _search = new MaterialSearch(catalogue);
                _lastQuery = "\0";
                _picked = -1;
                _modelFacet = null;
                _matrix.Read(catalogue);
                _textures.Clear();
            }

            if (_target < 0 || _target >= document.Models[0].Shapes.Count)
                _target = state.SelectedShapes.Count > 0 && state.SelectedShapes.First() is { Model: 0 } first && first.Shape < document.Models[0].Shapes.Count ? first.Shape : 0;
            int? attributes = ShapeSkin(document);
            string[]? have = ShapeAttributes(document);
            Refresh(catalogue, attributes, have);
            Header(catalogue, attributes, document);
            float body = ImGui.GetContentRegionAvail().Y;
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 0));
            ImGui.BeginChild("facets", new Vector2(FacetWidth, body), ImGuiChildFlags.None);
            Facets();
            ImGui.EndChild();
            ImGui.SameLine();
            ImGui.BeginChild("materials", new Vector2(ImGui.GetContentRegionAvail().X - DetailWidth - 8f, body), ImGuiChildFlags.None);
            List(catalogue, document);
            ImGui.EndChild();
            ImGui.SameLine();
            ImGui.BeginChild("detail", new Vector2(0, body), ImGuiChildFlags.None);
            Detail(document, catalogue, attributes, have);
            ImGui.EndChild();
            ImGui.PopStyleVar();
        }

        if (ImGui.IsKeyPressed(ImGuiKey.Escape) && !ImGui.IsAnyItemActive()) ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
        ImGui.PopStyleVar();
    }

    // Until the game's materials are read there is nothing to browse; the status says how far it is, or what to add.
    private void Waiting()
    {
        Vector2 size = ImGui.GetContentRegionAvail();
        ImGui.Dummy(new Vector2(0, size.Y / 2f - 30f));
        Centered(state.CatalogueStatus ?? "The game's materials have not been read: add the game's romfs folder in Preferences.", Theme.TextDim, size.X);
        ImGui.Dummy(new Vector2(0, 8));
        ImGui.SetCursorPosX((size.X - 90f) / 2f);
        if (ImGui.Button("Close", new Vector2(90, 0))) ImGui.CloseCurrentPopup();
    }

    private static void Centered(string text, Vector4 color, float width)
    {
        float room = Math.Max(40f, width - 40f);
        string shown = Props.Elide(text, room);
        ImGui.SetCursorPosX(Math.Max(0f, (width - ImGui.CalcTextSize(shown).X) / 2f));
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(shown);
        ImGui.PopStyleColor();
    }

    // Runs the search again only when what it depends on changed, then narrows by the model and counts the models that are left.
    private void Refresh(MaterialCatalogue catalogue, int? attributes, string[]? have)
    {
        string attributesKey = attributes + "|" + (have is null ? "" : string.Join(',', have));
        bool onlyCompatible = _onlyCompatible && attributes is not null;
        string textures = _textures.Key;
        if (_filter != _lastQuery || onlyCompatible != _lastOnly || attributesKey != _lastAttributesKey || textures != _lastTextures)
        {
            _base = _search!.Run(_filter, attributes, have, onlyCompatible, _textures);
            (_lastQuery, _lastOnly, _lastAttributesKey, _lastTextures) = (_filter, onlyCompatible, attributesKey, textures);
            _lastModel = "\0";
        }

        if (_modelFacet == _lastModel) return;
        _lastModel = _modelFacet ?? "";
        Dictionary<string, int> models = [];
        _matches = [];
        foreach (MaterialMatch match in _base)
        {
            string model = catalogue.ModelOf(catalogue.Entries[match.Entry]);
            models[model] = models.GetValueOrDefault(model) + 1;
            if (_modelFacet is null || model == _modelFacet) _matches.Add(match);
        }

        _modelFacets = [.. models.OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase).Select(m => (m.Key, m.Value))];
        if (_picked >= 0 && !_matches.Any(m => m.Entry == _picked)) _picked = -1;
    }

    private void Header(MaterialCatalogue catalogue, int? attributes, ModelDocument document)
    {
        float width = ImGui.GetContentRegionAvail().X;
        float targetWidth = MathF.Min(290f, width * 0.3f);
        ImGui.SetNextItemWidth(MathF.Max(120f, width - 160f - targetWidth - 10f));
        ImGui.InputTextWithHint("##filter", "Search materials and models   (@model  #shader)", ref _filter, 128);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(targetWidth);
        IReadOnlyList<ShapeData> shapes = document.Models[0].Shapes;
        if (ImGui.BeginCombo("##target", $"For: {shapes[_target].Name}"))
        {
            for (int i = 0; i < shapes.Count; i++)
                if (ImGui.Selectable($"{shapes[i].Name}##t{i}", i == _target)) { _target = i; _lastAttributesKey = null; }
            ImGui.EndCombo();
        }

        if (ImGui.IsItemHovered()) ImGui.SetTooltip("The object the material is for. What a material needs from the vertex data depends on the object, so only the materials this object can be drawn with count as compatible.");
        ImGui.SameLine();
        ImGui.BeginDisabled(attributes is null);
        bool only = _onlyCompatible && attributes is not null;
        if (ImGui.Checkbox("Only compatible", ref only)) _onlyCompatible = only;
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(attributes is null ? "Nothing is known about the object, so every material counts." : "Hide the materials the game does not have for an object with this many bones per vertex.");
        ImGui.EndDisabled();
        string game = state.CatalogueGame switch { ShadedGame.Botw => "Breath of the Wild", ShadedGame.Totk => "Tears of the Kingdom", ShadedGame.Oot => "Ocarina of Time", _ => "The game" };
        GeneralPage.Dim($"{game}: {_matches.Count:N0} of {catalogue.Entries.Count:N0} materials" + (attributes is null || _onlyCompatible ? "." : $", {_matches.Count(m => m.Compatible):N0} can draw {SelectionLabel()}."));
        ImGui.Dummy(new Vector2(0, 6));
    }

    // The left column: the textures wanted, as tall as its rows up to most of the column, then the models that are left, each a row with its count; a click narrows to it and a second click lets go.
    private void Facets()
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.SectionBody);
        if (!_matrix.IsEmpty)
        {
            ImGui.BeginChild("textureFacets", new Vector2(0, MathF.Min(_matrix.Height, ImGui.GetContentRegionAvail().Y * 0.65f)), ImGuiChildFlags.None);
            ImGui.Dummy(new Vector2(0, 4));
            _matrix.Draw(_textures);
            ImGui.EndChild();
            ImGui.Dummy(new Vector2(0, 8));
        }

        ImGui.BeginChild("modelFacets", new Vector2(0, 0), ImGuiChildFlags.None);
        ImGui.Dummy(new Vector2(0, 4));
        ImGui.SetCursorPosX(10f);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextBright);
        ImGui.TextUnformatted("Model");
        ImGui.PopStyleColor();
        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted($"  {_modelFacets.Count:N0}");
        ImGui.PopStyleColor();
        ImGui.Dummy(new Vector2(0, 4));
        _modelFacet = FacetList(_modelFacets, _modelFacet);
        ImGui.EndChild();
        ImGui.PopStyleColor();
    }

    private static string? FacetList(List<(string Name, int Count)> facets, string? current)
    {
        string? result = current;
        float width = ImGui.GetContentRegionAvail().X;
        (int first, int last, float start) = Clip(facets.Count, FacetRow);
        for (int i = first; i < last; i++)
        {
            (string name, int count) = facets[i];
            bool on = name == current;
            Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, FacetRow);
            bool clicked = ImGui.InvisibleButton($"mo{i}", new Vector2(width, FacetRow));
            bool hot = ImGui.IsItemHovered();
            ImDrawListPtr draw = ImGui.GetWindowDrawList();
            if (on) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = 0.8f }), 4f);
            else if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x333333)), 4f);
            string number = count.ToString("N0");
            float numberWidth = ImGui.CalcTextSize(number).X, y = min.Y + (FacetRow - ImGui.GetTextLineHeight()) / 2f;
            draw.AddText(new Vector2(max.X - 10f - numberWidth, y), ImGui.GetColorU32(on ? Theme.TextBright : Theme.TextDim), number);
            draw.AddText(new Vector2(min.X + 10f, y), ImGui.GetColorU32(on ? Theme.TextBright : Theme.Text), Props.Elide(name, width - numberWidth - 32f));
            if (clicked) result = on ? null : name;
        }

        EndClip(facets.Count, FacetRow, start);
        return result;
    }

    // The list of materials with a header of its columns.
    private void List(MaterialCatalogue catalogue, ModelDocument document)
    {
        float width = ImGui.GetContentRegionAvail().X;
        float nameWidth = Math.Max(180f, width * 0.5f);
        ImDrawListPtr head = ImGui.GetWindowDrawList();
        Vector2 at = ImGui.GetCursorScreenPos();
        uint dim = ImGui.GetColorU32(Theme.TextDim);
        head.AddText(at + new Vector2(10f, 3f), dim, "material");
        head.AddText(at + new Vector2(10f + nameWidth, 3f), dim, "model");
        ImGui.Dummy(new Vector2(width, 22f));
        head.AddLine(new Vector2(at.X, at.Y + 21f), new Vector2(at.X + width, at.Y + 21f), ImGui.GetColorU32(Theme.Separator));
        ImGui.BeginChild("rows", new Vector2(0, 0), ImGuiChildFlags.None);
        if (_matches.Count == 0)
        {
            ImGui.Dummy(new Vector2(0, 40));
            Centered("No material matches.", Theme.TextDim, ImGui.GetContentRegionAvail().X);
            if (!_textures.IsEmpty)
            {
                ImGui.Dummy(new Vector2(0, 4));
                Centered("Clear some of the textures asked for to see more.", Theme.TextDim, ImGui.GetContentRegionAvail().X);
            }

            if (_onlyCompatible && state.SelectedShapes.Count > 0)
            {
                ImGui.Dummy(new Vector2(0, 4));
                Centered("Turn off Only compatible to see the ones the selection cannot draw.", Theme.TextDim, ImGui.GetContentRegionAvail().X);
            }
        }

        width = ImGui.GetContentRegionAvail().X;
        (int first, int last, float start) = Clip(_matches.Count, RowHeight);
        for (int i = first; i < last; i++)
        {
            MaterialMatch match = _matches[i];
            MaterialEntry entry = catalogue.Entries[match.Entry];
            bool selected = _picked == match.Entry;
            Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, RowHeight);
            bool clicked = ImGui.InvisibleButton($"##e{match.Entry}", new Vector2(width, RowHeight));
            bool hot = ImGui.IsItemHovered();
            ImDrawListPtr draw = ImGui.GetWindowDrawList();
            if (selected) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = 0.85f }), 4f);
            else if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x333333)), 4f);
            else if (i % 2 == 1) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x272727)), 4f);
            float y = min.Y + (RowHeight - ImGui.GetTextLineHeight()) / 2f;
            uint text = ImGui.GetColorU32(selected ? Theme.TextBright : match.Compatible ? Theme.Text : Theme.TextDim with { W = 0.6f });
            draw.AddText(new Vector2(min.X + 10f, y), text, Props.Elide(entry.Name, nameWidth - 12f));
            draw.AddText(new Vector2(min.X + 10f + nameWidth, y), ImGui.GetColorU32(selected ? Theme.TextBright : Theme.TextDim), Props.Elide(catalogue.ModelOf(entry), width - nameWidth - 20f));
            if (clicked)
            {
                if (_picked != match.Entry) _newName = "";
                _picked = match.Entry;
            }

            if (hot && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left)) AddPicked(document, catalogue);
        }

        EndClip(_matches.Count, RowHeight, start);
        ImGui.EndChild();
    }

    // The right column: a picture of the picked material and everything about it, and the way to add it.
    private void Detail(ModelDocument document, MaterialCatalogue catalogue, int? attributes, string[]? have)
    {
        // The body takes what the footer under it leaves, so the footer ends where the other columns do; with nothing picked there is no footer.
        bool picked = _picked >= 0 && _picked < catalogue.Entries.Count;
        (string Text, Vector4 Color)[] notes = picked ? [.. Notes(document, catalogue.Kinds[catalogue.Entries[_picked].Kind], attributes, have)] : [];
        float room = ImGui.GetContentRegionAvail().X;
        float footer = picked ? FooterGap * 2f + ImGui.GetFrameHeight() + AddHeight + notes.Sum(n => ImGui.CalcTextSize(n.Text, false, room).Y + FooterGap) : 0f;
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.SectionBody);
        ImGui.BeginChild("detailBody", new Vector2(0, -footer), ImGuiChildFlags.None, ImGuiWindowFlags.None);
        if (!picked)
        {
            ImGui.Dummy(new Vector2(0, 60));
            float inside = ImGui.GetContentRegionAvail().X;
            Centered("Pick a material", Theme.TextBright, inside);
            ImGui.Dummy(new Vector2(0, 4));
            Centered("to see it, what it sets and what it needs,", Theme.TextDim, inside);
            Centered("and to add it.", Theme.TextDim, inside);
            ImGui.EndChild();
            ImGui.PopStyleColor();
            return;
        }

        MaterialEntry entry = catalogue.Entries[_picked];
        MaterialKind kind = catalogue.Kinds[entry.Kind];
        float width = ImGui.GetContentRegionAvail().X - 24f;
        ImGui.Dummy(new Vector2(0, 10));
        Indented(() => Preview(document, catalogue, entry, width));
        ImGui.Dummy(new Vector2(0, 8));
        Indented(() =>
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextBright);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            ImGui.TextUnformatted(entry.Name);
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();
            GeneralPage.Dim($"from {catalogue.ModelOf(entry)}, like {kind.Uses:N0} {(kind.Uses == 1 ? "material" : "materials")} in the game");
        });

        IReadOnlyList<string> samplers = catalogue.SamplersOf(entry);
        if (samplers.Count > 0) Group($"Textures  {samplers.Count}", () => { foreach (string sampler in samplers) Row(sampler, SamplerHints.Find(sampler)?.Title, width); }, width);
        if (kind.Attributes.Count > 0)
            Group($"Vertex data  {kind.Attributes.Count}", () =>
            {
                foreach (string attribute in kind.Attributes)
                {
                    bool there = have is null || have.Contains(attribute) || VertexAttributes.IsSkin(attribute);
                    bool made = !there && VertexAttributes.CanMake(attribute);
                    Row(attribute, have is null ? null : there ? "in the object" : made ? "will be added" : "missing", width, have is null ? null : there ? Good : made ? null : Bad);
                }
            }, width);
        // Options come last: a material can set hundreds, which would bury what it takes.
        if (kind.Options.Count > 0) Group($"Options  {kind.Options.Count}", () => { foreach (var option in kind.Options.OrderBy(o => o.Key, StringComparer.Ordinal)) Row(option.Key, option.Value, width); }, width);
        ImGui.Dummy(new Vector2(0, 8));
        ImGui.EndChild();
        ImGui.PopStyleColor();
        ImGui.Dummy(new Vector2(0, FooterGap));
        Footer(document, catalogue, entry, notes);
    }

    // What is said above the button: what is wrong with adding the picked material as things are, and what adding it changes in the object. A material with neither says nothing.
    private IEnumerable<(string Text, Vector4 Color)> Notes(ModelDocument document, MaterialKind kind, int? skinCount, string[]? have)
    {
        if (NameTaken(document)) yield return ("A material of that name is already in the model.", Bad);
        if (skinCount is { } skin && SkinFit.Target(kind.SkinCounts.Keys, skin) is null)
            yield return (kind.SkinCounts.Count == 0 ? "The game uses this material on no object." : $"The object has {skin} bones per vertex; this material needs {string.Join(" or ", kind.SkinCounts.Keys.Order())}.", Bad);
        if (have is null) yield break;
        string[] lacking = [.. kind.Attributes.Where(a => !have.Contains(a) && !VertexAttributes.IsSkin(a) && !VertexAttributes.CanMake(a))];
        if (lacking.Length > 0) yield return ($"The object lacks {string.Join(", ", lacking)}.", Bad);
        string[] added = [.. VertexAttributes.Missing(kind.Attributes, have)];
        if (added.Length > 0) yield return ($"Adds {string.Join(", ", added)} to the object.", Theme.TextDim);
    }

    // The picture the game's renderer draws of the material, on the model it is from or on the object it is for (a switch picks); the room is kept while it is made.
    private void Preview(ModelDocument document, MaterialCatalogue catalogue, MaterialEntry entry, float width)
    {
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, width * 0.75f);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x1b1b1b)), 6f);
        ShadedFrame? frame = null;
        string note = "";
        if (state.Shaded is { } shaded && state.CatalogueRomfs is { } romfs)
        {
            string file = Path.Combine(romfs, catalogue.FileOf(entry));
            CataloguePreviewRequest request = _previewOnTarget && _target >= 0 && _target < document.Models[0].Shapes.Count
                ? new($"object|{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(document)}|{_target}|{file}|{entry.Key}", file, entry.Name, document, _target, new AddMaterial(0, catalogue.FileOf(entry), entry.Key, entry.Name), SkinFor(catalogue.Kinds[entry.Kind], document), catalogue.Kinds[entry.Kind].Attributes)
                : new($"model|{file}|{entry.Key}", file, entry.Name, null, -1, null);
            frame = shaded.CataloguePreview(request);
            note = shaded.CatalogueNote;
        }

        if (frame is not null)
        {
            // The picture is square and the box is not: it is shown as large as fits, in the middle.
            float side = Math.Min(max.X - min.X, max.Y - min.Y);
            Vector2 centre = (min + max) / 2f;
            draw.AddImageRounded((IntPtr)images.Get(frame), centre - new Vector2(side) / 2f, centre + new Vector2(side) / 2f, Vector2.Zero, Vector2.One, 0xFFFFFFFF, 6f);
        }
        else
        {
            ImGui.SetCursorScreenPos(min + new Vector2(12f, 12f));
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width - 24f);
            ImGui.TextUnformatted(note.Length > 0 ? note : "Preparing the preview...");
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();
        }

        ImGui.SetCursorScreenPos(new Vector2(min.X, max.Y + 6f));
        float half = (width - 6f) / 2f;
        string onShape = _target >= 0 && _target < document.Models[0].Shapes.Count ? document.Models[0].Shapes[_target].Name : "the object";
        if (Switch("Original", !_previewOnTarget, half, "The material on the model it comes from.")) _previewOnTarget = false;
        ImGui.SameLine(0f, 6f);
        if (Switch(Props.Elide(onShape, half - 20f), _previewOnTarget, half, $"The material put on {onShape}: a copy of your model is drawn, so nothing in it changes.")) _previewOnTarget = true;
    }

    // One of two side by side buttons, lit when it is the one that is on.
    private static bool Switch(string label, bool on, float width, string tip)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, on ? Theme.Accent : Theme.Button);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, on ? Theme.AccentHover : Theme.ButtonHover);
        bool clicked = ImGui.Button($"{label}##switch{width}", new Vector2(width, 24f));
        ImGui.PopStyleColor(2);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(tip);
        return clicked;
    }

    // The name to give the copy, the notes on adding it, and the button.
    private void Footer(ModelDocument document, MaterialCatalogue catalogue, MaterialEntry entry, (string Text, Vector4 Color)[] notes)
    {
        if (_newName.Length == 0) _newName = NewName(document, entry.Name);
        float width = ImGui.GetContentRegionAvail().X;
        ImGui.SetNextItemWidth(width);
        ImGui.InputTextWithHint("##name", "Name in this model", ref _newName, 96);
        ImGui.Dummy(new Vector2(0, FooterGap));
        foreach ((string text, Vector4 color) in notes)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            ImGui.PushTextWrapPos(0f);
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();
            ImGui.Dummy(new Vector2(0, FooterGap));
        }

        ImGui.BeginDisabled(_newName.Trim().Length == 0 || NameTaken(document));
        ImGui.PushStyleColor(ImGuiCol.Button, Theme.Accent);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Theme.AccentHover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Theme.AccentActive);
        if (ImGui.Button("Add Material", new Vector2(width - 84f, AddHeight))) AddPicked(document, catalogue);
        ImGui.PopStyleColor(3);
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Close", new Vector2(76f, AddHeight))) ImGui.CloseCurrentPopup();
    }

    private bool NameTaken(ModelDocument document) => document.Models[0].Materials.Any(m => m.Name == _newName.Trim());

    private void AddPicked(ModelDocument document, MaterialCatalogue catalogue)
    {
        if (_picked < 0 || _picked >= catalogue.Entries.Count) return;
        MaterialEntry entry = catalogue.Entries[_picked];
        string name = _newName.Trim().Length > 0 ? _newName.Trim() : NewName(document, entry.Name);
        if (document.Models[0].Materials.Any(m => m.Name == name)) return;
        AddMaterial add = new(0, catalogue.FileOf(entry), entry.Key, name);
        if (_target >= 0 && _target < document.Models[0].Shapes.Count) state.Edit(new Batch("Add Material", [add, new SetShapeMaterial(0, _target, document.Models[0].Materials.Count, SkinFor(catalogue.Kinds[entry.Kind], document), catalogue.Kinds[entry.Kind].Attributes)]));
        else state.Edit(add);
        ImGui.CloseCurrentPopup();
    }

    private static void Indented(Action draw)
    {
        ImGui.Indent(12f);
        draw();
        ImGui.Unindent(12f);
    }

    // A title with a line under it and the group's content beneath, inset from the column's edges.
    private static void Group(string title, Action content, float width)
    {
        ImGui.Dummy(new Vector2(0, 12));
        Indented(() =>
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
            ImGui.TextUnformatted(title.ToLowerInvariant());
            ImGui.PopStyleColor();
            Vector2 at = ImGui.GetCursorScreenPos();
            ImGui.GetWindowDrawList().AddLine(at + new Vector2(0, 1), at + new Vector2(width, 1), ImGui.GetColorU32(Theme.Separator));
            ImGui.Dummy(new Vector2(0, 5));
            content();
        });
    }

    // One line of a list: the name on the left and, when there is one, its value in a column on the right.
    private static void Row(string label, string? value, float width, Vector4? valueColor = null)
    {
        float valueWidth = value is null ? 0f : Math.Min(ImGui.CalcTextSize(value).X, width * 0.4f);
        ImGui.TextUnformatted(Props.Elide(label, width - valueWidth - 12f));
        if (ImGui.IsItemHovered() && ImGui.CalcTextSize(label).X > width - valueWidth - 12f) ImGui.SetTooltip(label);
        if (value is null) return;
        ImGui.SameLine(width - valueWidth);
        ImGui.PushStyleColor(ImGuiCol.Text, valueColor ?? Theme.TextDim);
        ImGui.TextUnformatted(Props.Elide(value, valueWidth));
        ImGui.PopStyleColor();
    }

    // Only the rows in view are drawn: the cursor jumps over the rows above and, at the end, below, so the scroll bar still spans the whole list.
    private static (int First, int Last, float Start) Clip(int count, float row)
    {
        float start = ImGui.GetCursorPosY();
        int first = Math.Max(0, (int)(ImGui.GetScrollY() / row) - 1);
        int last = Math.Min(count, first + (int)(ImGui.GetWindowHeight() / row) + 3);
        ImGui.SetCursorPosY(start + first * row);
        return (first, last, start);
    }

    private static void EndClip(int count, float row, float start)
    {
        ImGui.SetCursorPosY(start + count * row);
        ImGui.Dummy(Vector2.Zero);
    }

    // The vertex attributes of the object the material is for, or null when it has none listed.
    private string[]? ShapeAttributes(ModelDocument document)
    {
        if (document.Models.Count == 0 || _target < 0 || _target >= document.Models[0].Shapes.Count) return null;
        IReadOnlyList<string> attributes = document.Models[0].Shapes[_target].Attributes;
        return attributes.Count == 0 ? null : [.. attributes];
    }

    // The skin count the object is given for a material of this kind (raised within its layout when the game has the kind only with more bones), or -1 to leave it.
    private int SkinFor(MaterialKind kind, ModelDocument document) => ShapeSkin(document) is { } skin && SkinFit.Target(kind.SkinCounts.Keys, skin) is { } target ? target : -1;

    // The bones per vertex of the object the material is for, or null when there is none chosen.
    private int? ShapeSkin(ModelDocument document) =>
        document.Models.Count == 0 || _target < 0 || _target >= document.Models[0].Shapes.Count ? null : document.Models[0].Shapes[_target].SkinCount;

    private string SelectionLabel() => state.Document is { } d && _target >= 0 && _target < d.Models[0].Shapes.Count ? d.Models[0].Shapes[_target].Name : "the object";

    // The material's name with a number, taken until nothing in the model has it.
    private static string NewName(ModelDocument document, string stem)
    {
        HashSet<string> taken = [.. document.Models[0].Materials.Select(m => m.Name)];
        if (!taken.Contains(stem)) return stem;
        for (int n = 1; ; n++)
        {
            string name = $"{stem}_{n}";
            if (!taken.Contains(name)) return name;
        }
    }
}
