using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that browses every material of the game's models, to pick one to add to a model of the open file or to put in the place of one of its materials.</summary>
/// <remarks>
/// Three columns. On the left the textures the material is wanted to take (see <see cref="SamplerMatrix"/>), which are kept until another game's materials are shown, and under them the models, each with how many materials are left under it. In the middle is the list of materials and the model each is in; the ones the selected objects cannot feed are dimmed. On the right is a picture of the
/// picked material drawn by the game's renderer on the model it is from (made in the background, so moving through the list never waits), then its textures, vertex data and options, the vertex data marked against what the objects
/// it is meant for have, and the button.
/// The window adds a material to the object chosen at the top, or, opened to replace one (<see cref="OpenReplace"/>), puts the picked material in that one's place, the choice at the top then being which
/// material. Typing the name of a material the model has does the same for that material, the name staying open to change. Where it goes is a <see cref="MaterialPlacement"/>, and what is said above the
/// button is <see cref="PlacementNotes"/>. A picked material stays picked when the objects it is meant for change, and while Only compatible is on one they cannot take keeps the button off.
/// What is typed narrows the list (see <see cref="MaterialSearch"/>): words match the material's name, its model and its shader; <c>@Link</c> looks in model names only. Only the materials the objects can
/// draw are listed until that is turned off. The whole list is kept and only the rows in view are drawn.
/// </remarks>
public sealed class AddMaterialPicker(StudioState state, FrameImage images)
{
    // What follows ### names the popup, so its title can say what it is doing.
    private const string PopupName = "###materialPicker";
    private const float RowHeight = 24f, FacetRow = 22f, DetailWidth = 360f, FacetWidth = 250f, FooterGap = 8f, AddHeight = 28f;

    private readonly SamplerFilter _textures = new();
    private readonly SamplerMatrix _matrix = new();
    private string _filter = "";
    private bool _wantOpen, _onlyCompatible = true, _replaces;
    // What the list was last made from: what the user asked of it, and what was searched for with that.
    private (string Text, string Textures, bool Only, string? Model) _lastAsked;
    private (string Text, string Textures, bool Only, string Objects) _lastFound;
    private MaterialCatalogue? _searched;
    private MaterialSearch? _search;
    private IReadOnlyList<MaterialMatch> _base = [];
    private List<MaterialMatch> _matches = [];
    private List<(string Name, int Count)> _modelFacets = [];
    private string? _modelFacet;
    private int _picked = -1, _model, _target = -1, _replacing = -1;
    private bool _previewOnTarget;
    private string _newName = "";

    public void Open()
    {
        _wantOpen = true;
        _picked = -1;
        (_lastAsked, _lastFound) = (default, default);
        _onlyCompatible = true;
        _modelFacet = null;
        _model = state.SelectedModel;
        _target = -1;
        _replacing = -1;
        _replaces = false;
        _newName = "";
    }

    // Opens the window to put the picked material in the place of one a model has.
    public void OpenReplace(int model, int material)
    {
        Open();
        _model = model;
        _replacing = material;
        _replaces = true;
    }

    private string Title => (_replaces ? "Replace Material" : "Add Material") + PopupName;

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
                (_lastAsked, _lastFound) = (default, default);
                _picked = -1;
                _modelFacet = null;
                _matrix.Read(catalogue);
                _textures.Clear();
            }

            if ((uint)_model >= (uint)document.Models.Count) _model = 0;
            ModelData chosen = document.Models[_model];
            if (_target < 0 || _target >= chosen.Shapes.Count)
                _target = state.SelectedShapes.Count > 0 && state.SelectedShapes.First() is { } first && first.Model == _model && first.Shape < chosen.Shapes.Count ? first.Shape : 0;
            // An undo behind the window can take away the material being replaced.
            if (_replacing >= chosen.Materials.Count) _replacing = -1;
            MaterialPlacement meant = Placement(document, _newName);
            _replaces = meant.Replaces;
            Refresh(catalogue, meant.SkinCounts, meant.Attributes);
            Header(catalogue, meant, document);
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
            Detail(document, catalogue);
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

    // Runs the search again only when what it depends on changed, then narrows by the model and counts the models that are left. A picked material is let go when something asked of the list leaves it out, and
    // kept when it only stops suiting the objects (another name typed, another object chosen), so the notes can say why.
    private void Refresh(MaterialCatalogue catalogue, IReadOnlyList<int>? skins, IReadOnlyList<string>? have)
    {
        string textures = _textures.Key;
        (string, string, bool, string?) asked = (_filter, textures, _onlyCompatible, _modelFacet);
        (string, string, bool, string) found = (_filter, textures, _onlyCompatible && skins is not null, string.Join(',', skins ?? []) + "|" + string.Join(',', have ?? []));
        bool narrowed = asked != _lastAsked, search = found != _lastFound;
        if (!narrowed && !search) return;
        if (search) _base = _search!.Run(_filter, skins, have, found.Item3, _textures);
        (_lastAsked, _lastFound) = (asked, found);
        Dictionary<string, int> models = [];
        _matches = [];
        foreach (MaterialMatch match in _base)
        {
            string model = catalogue.ModelOf(catalogue.Entries[match.Entry]);
            models[model] = models.GetValueOrDefault(model) + 1;
            if (_modelFacet is null || model == _modelFacet) _matches.Add(match);
        }

        _modelFacets = [.. models.OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase).Select(m => (m.Key, m.Value))];
        if (narrowed && _picked >= 0 && !_matches.Any(m => m.Entry == _picked)) _picked = -1;
    }

    private void Header(MaterialCatalogue catalogue, MaterialPlacement meant, ModelDocument document)
    {
        float width = ImGui.GetContentRegionAvail().X;
        float targetWidth = MathF.Min(290f, width * 0.3f);
        float modelWidth = document.Models.Count > 1 ? MathF.Min(220f, width * 0.2f) : 0f;
        ImGui.SetNextItemWidth(MathF.Max(120f, width - 160f - targetWidth - 10f - (modelWidth > 0f ? modelWidth + 8f : 0f)));
        ImGui.InputTextWithHint("##filter", "Search materials and models   (@model  #shader)", ref _filter, 128);
        ImGui.SameLine();
        if (modelWidth > 0f) ModelChoice(document, modelWidth);
        ImGui.SetNextItemWidth(targetWidth);
        if (meant.Replaces) ReplacedChoice(document.Models[_model], meant.Replaced);
        else ObjectChoice(document.Models[_model]);
        ImGui.SameLine();
        bool unknown = meant.SkinCounts is null;
        ImGui.BeginDisabled(unknown);
        bool only = _onlyCompatible && !unknown;
        if (ImGui.Checkbox("Only compatible", ref only)) _onlyCompatible = only;
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(unknown ? "No object takes the material, so every material counts." : "Hide the materials the game does not have for objects with this many bones per vertex.");
        ImGui.EndDisabled();
        string game = state.CatalogueGame switch { ShadedGame.Botw => "Breath of the Wild", ShadedGame.Totk => "Tears of the Kingdom", ShadedGame.Oot => "Ocarina of Time", _ => "The game" };
        string subject = meant.Shapes.Count == 1 ? meant.Shapes[0].Name : $"all {meant.Shapes.Count} objects";
        GeneralPage.Dim($"{game}: {_matches.Count:N0} of {catalogue.Entries.Count:N0} materials" + (unknown || _onlyCompatible ? "." : $", {_matches.Count(m => m.Compatible):N0} can draw {subject}."));
        ImGui.Dummy(new Vector2(0, 6));
    }

    // Another model has its own objects and materials, so what was chosen among them starts over.
    private void ModelChoice(ModelDocument document, float width)
    {
        int model = _model;
        if (ModelCombo.Draw(document, ref model, "##model", width))
        {
            (_model, _target, _newName) = (model, -1, "");
            if (_replacing >= 0) _replacing = 0;
        }

        if (ImGui.IsItemHovered()) ImGui.SetTooltip("The model of the file the material is for.");
        ImGui.SameLine();
    }

    private void ObjectChoice(ModelData model)
    {
        if (ImGui.BeginCombo("##target", (uint)_target < (uint)model.Shapes.Count ? $"For: {model.Shapes[_target].Name}" : "For: no object"))
        {
            for (int i = 0; i < model.Shapes.Count; i++)
                if (ImGui.Selectable($"{model.Shapes[i].Name}##t{i}", i == _target)) _target = i;
            ImGui.EndCombo();
        }

        if (ImGui.IsItemHovered()) ImGui.SetTooltip("The object the material is for. What a material needs from the vertex data depends on the object, so only the materials this object can be drawn with count as compatible.");
    }

    private void ReplacedChoice(ModelData model, int replaced)
    {
        if (ImGui.BeginCombo("##replacing", $"Replace: {model.Materials[replaced].Name}"))
        {
            for (int i = 0; i < model.Materials.Count; i++)
            {
                if (!ImGui.Selectable($"{model.Materials[i].Name}##r{i}", i == replaced)) continue;
                // Opened to replace, the choice is the target; otherwise the typed name is, so it follows.
                if (_replacing >= 0) _replacing = i;
                else _newName = model.Materials[i].Name;
            }

            ImGui.EndCombo();
        }

        if (ImGui.IsItemHovered()) ImGui.SetTooltip("The material whose place the picked one takes. Only the materials its objects can be drawn with count as compatible.");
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
            if (on) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = 0.8f }), Theme.ListRounding);
            else if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x333333)), Theme.ListRounding);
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
            if (selected) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = 0.85f }), Theme.ListRounding);
            else if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x333333)), Theme.ListRounding);
            else if (i % 2 == 1) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x272727)), Theme.ListRounding);
            float y = min.Y + (RowHeight - ImGui.GetTextLineHeight()) / 2f;
            uint text = ImGui.GetColorU32(selected ? Theme.TextBright : match.Compatible ? Theme.Text : Theme.TextDim with { W = 0.6f });
            draw.AddText(new Vector2(min.X + 10f, y), text, Props.Elide(entry.Name, nameWidth - 12f));
            draw.AddText(new Vector2(min.X + 10f + nameWidth, y), ImGui.GetColorU32(selected ? Theme.TextBright : Theme.TextDim), Props.Elide(catalogue.ModelOf(entry), width - nameWidth - 20f));
            if (clicked)
            {
                // A name that asks to replace a material is kept while materials are browsed for it; a name for a new one follows the pick.
                if (_picked != match.Entry && MaterialPlacement.IndexOf(document.Models[_model], _newName.Trim()) < 0) _newName = "";
                _picked = match.Entry;
            }

            // A double click adds at once; a replacement is only made by the button under the question.
            if (hot && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left) && !Placement(document, _newName).Replaces) Place(document, catalogue);
        }

        EndClip(_matches.Count, RowHeight, start);
        ImGui.EndChild();
    }

    // The right column: a picture of the picked material and everything about it, and the way to add it.
    private void Detail(ModelDocument document, MaterialCatalogue catalogue)
    {
        // The body takes what the footer under it leaves, so the footer ends where the other columns do; with nothing picked there is no footer.
        bool picked = _picked >= 0 && _picked < catalogue.Entries.Count;
        if (picked && _replacing < 0 && _newName.Length == 0) _newName = NewName(document.Models[_model], catalogue.Entries[_picked].Name);
        MaterialPlacement placement = Placement(document, _newName);
        (string Text, Vector4 Color)[] notes = picked ? [.. PlacementNotes.For(document.Models[_model], placement, catalogue.Kinds[catalogue.Entries[_picked].Kind], catalogue.SamplersOf(catalogue.Entries[_picked]))] : [];
        float room = ImGui.GetContentRegionAvail().X;
        float named = _replacing < 0 ? ImGui.GetFrameHeight() + FooterGap : 0f;
        float footer = picked ? FooterGap + named + AddHeight + notes.Sum(n => ImGui.CalcTextSize(n.Text, false, room).Y + FooterGap) : 0f;
        IReadOnlyList<string>? have = placement.Attributes;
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
        Indented(() => Preview(document, placement, catalogue, entry, width));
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
                    Row(attribute, have is null ? null : there ? "in the object" : made ? "will be added" : "missing", width, have is null ? null : there ? Theme.Good : made ? null : Theme.Bad);
                }
            }, width);
        // Options come last: a material can set hundreds, which would bury what it takes.
        if (kind.Options.Count > 0) Group($"Options  {kind.Options.Count}", () => { foreach (var option in kind.Options.OrderBy(o => o.Key, StringComparer.Ordinal)) Row(option.Key, option.Value, width); }, width);
        ImGui.Dummy(new Vector2(0, 8));
        ImGui.EndChild();
        ImGui.PopStyleColor();
        ImGui.Dummy(new Vector2(0, FooterGap));
        Footer(document, catalogue, placement, notes);
    }

    // The picture the game's renderer draws of the material, on the model it is from or on the object it is for (a switch picks); the room is kept while it is made.
    private void Preview(ModelDocument document, MaterialPlacement placement, MaterialCatalogue catalogue, MaterialEntry entry, float width)
    {
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, width * 0.75f);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x1b1b1b)), 6f);
        ShadedFrame? frame = null;
        string note = "";
        if (state.Shaded is { } shaded && state.CatalogueRomfs is { } romfs)
        {
            string file = Path.Combine(romfs, catalogue.FileOf(entry));
            frame = shaded.CataloguePreview(_previewOnTarget && placement.Shapes.Count > 0 ? OnModel(document, placement, catalogue, entry, file) : new($"model|{file}|{entry.Key}", file, entry.Name));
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
        // With no object to draw it on there is only the original, and nothing to switch.
        if (placement.Shapes.Count == 0) return;
        float half = (width - 6f) / 2f;
        string onShape = placement.Shapes.Count == 1 ? placement.Shapes[0].Name : "your model";
        if (Switch("Original", !_previewOnTarget, half, "The material on the model it comes from.")) _previewOnTarget = false;
        ImGui.SameLine(0f, 6f);
        if (Switch(Props.Elide(onShape, half - 20f), _previewOnTarget, half, $"The material put on {onShape}: a copy of your model is drawn, so nothing in it changes.")) _previewOnTarget = true;
    }

    // A picture of a copy of the open model with the material put in it as the button would; one that is added goes by a name nothing else has.
    private CataloguePreviewRequest OnModel(ModelDocument document, MaterialPlacement placement, MaterialCatalogue catalogue, MaterialEntry entry, string file)
    {
        MaterialPlacement shown = placement.Replaces ? placement : MaterialPlacement.OnObject(document.Models[_model], _model, _target, CataloguePreviewRequest.AddedName);
        string seen = shown.Replaces ? document.Models[_model].Materials[shown.Replaced].Name : CataloguePreviewRequest.AddedName;
        string key = $"object|{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(document)}|{_model}|{_replacing}|{shown.Replaced}|{_target}|{file}|{entry.Key}";
        return new(key, file, seen, document, shown.Edit(catalogue.FileOf(entry), entry.Key, catalogue.Kinds[entry.Kind]), _model);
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

    // The name to give a copy that is added, the notes, and the button.
    private void Footer(ModelDocument document, MaterialCatalogue catalogue, MaterialPlacement placement, (string Text, Vector4 Color)[] notes)
    {
        float width = ImGui.GetContentRegionAvail().X;
        if (_replacing < 0)
        {
            ImGui.SetNextItemWidth(width);
            ImGui.InputTextWithHint("##name", "Name in this model", ref _newName, 96);
            ImGui.Dummy(new Vector2(0, FooterGap));
        }

        foreach ((string text, Vector4 color) in notes)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            ImGui.PushTextWrapPos(0f);
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();
            ImGui.Dummy(new Vector2(0, FooterGap));
        }

        bool unsuited = _onlyCompatible && !placement.Suits(catalogue.Kinds[catalogue.Entries[_picked].Kind]);
        ImGui.BeginDisabled(unsuited || (!placement.Replaces && _newName.Trim().Length == 0));
        ImGui.PushStyleColor(ImGuiCol.Button, Theme.Accent);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Theme.AccentHover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Theme.AccentActive);
        if (ImGui.Button(placement.Replaces ? "Replace Material" : "Add Material", new Vector2(width - 84f, AddHeight))) Place(document, catalogue);
        ImGui.PopStyleColor(3);
        ImGui.EndDisabled();
        if (unsuited && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Turn off Only compatible to use it anyway.");
        ImGui.SameLine();
        if (ImGui.Button("Close", new Vector2(76f, AddHeight))) ImGui.CloseCurrentPopup();
    }

    // Where the picked material goes: in the place of the material the window was opened on, or on the object under the name.
    private MaterialPlacement Placement(ModelDocument document, string name) =>
        _replacing >= 0 ? MaterialPlacement.InPlaceOf(document.Models[_model], _model, _replacing) : MaterialPlacement.OnObject(document.Models[_model], _model, _target, name);

    private void Place(ModelDocument document, MaterialCatalogue catalogue)
    {
        if (_picked < 0 || _picked >= catalogue.Entries.Count) return;
        MaterialEntry entry = catalogue.Entries[_picked];
        string name = _newName.Trim().Length > 0 ? _newName : NewName(document.Models[_model], entry.Name);
        state.Edit(Placement(document, name).Edit(catalogue.FileOf(entry), entry.Key, catalogue.Kinds[entry.Kind]));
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

    // The material's name with a number, taken until nothing in the model has it.
    private static string NewName(ModelData model, string stem)
    {
        HashSet<string> taken = [.. model.Materials.Select(m => m.Name)];
        if (!taken.Contains(stem)) return stem;
        for (int n = 1; ; n++)
        {
            string name = $"{stem}_{n}";
            if (!taken.Contains(name)) return name;
        }
    }
}
