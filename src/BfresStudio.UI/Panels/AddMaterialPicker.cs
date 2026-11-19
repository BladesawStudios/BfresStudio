using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that browses every material of the game's models, to pick one to add to the open model.</summary>
/// <remarks>
/// Three columns. On the left the materials are narrowed by shading model and by model, each with how many materials are left under it. In the middle is the list: a dot says whether the model's objects can feed the material, then its name, model and
/// shading model. On the right is everything about the one picked: its shader, the options it sets, the textures it samples and the vertex data it reads, each marked against what the selected objects have, and the button to add it. What is typed
/// narrows the list (see <see cref="MaterialSearch"/>): words match the material's name, its model and its shader; <c>@Link</c> looks in model names only. Only the materials the model can draw are listed until that is turned off.
/// The whole list is kept and only the rows in view are drawn.
/// </remarks>
public sealed class AddMaterialPicker(StudioState state)
{
    private const string Title = "Add Material";
    private const float RowHeight = 26f, FacetRow = 22f, DetailWidth = 340f, FacetWidth = 250f;
    private static readonly Vector4 Good = Theme.Hex(0x8fcf9a), Bad = Theme.Hex(0xe58b8b);

    private string _filter = "";
    private string _lastQuery = "\0";
    private bool _wantOpen, _onlyCompatible = true, _lastOnly = true;
    private MaterialCatalogue? _searched;
    private MaterialSearch? _search;
    private IReadOnlyList<MaterialMatch> _base = [];
    private List<MaterialMatch> _matches = [];
    private List<(string Name, int Count)> _shadingFacets = [], _modelFacets = [];
    private string? _shadingFacet, _modelFacet, _lastAttributesKey;
    private string _lastShading = "\0", _lastModel = "\0";
    private int _picked = -1;
    private string _newName = "";

    public void Open()
    {
        _wantOpen = true;
        _picked = -1;
        _lastQuery = "\0";
        _onlyCompatible = true;
        _shadingFacet = _modelFacet = null;
    }

    public void Draw()
    {
        if (_wantOpen)
        {
            ImGui.OpenPopup(Title);
            _wantOpen = false;
        }

        ImGui.SetNextWindowSize(new Vector2(1240, 720), ImGuiCond.Appearing);
        ImGui.SetNextWindowSizeConstraints(new Vector2(900, 480), new Vector2(float.MaxValue));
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
                _shadingFacet = _modelFacet = null;
            }

            string[]? attributes = ShapeAttributes(document);
            Refresh(catalogue, attributes);
            Header(catalogue, attributes);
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
            Detail(document, catalogue, attributes);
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

    // Runs the search again only when what it depends on changed, then narrows by the two facets and counts what each facet would leave.
    private void Refresh(MaterialCatalogue catalogue, string[]? attributes)
    {
        string attributesKey = attributes is null ? "" : string.Join(',', attributes);
        bool onlyCompatible = _onlyCompatible && attributes is not null;
        if (_filter != _lastQuery || onlyCompatible != _lastOnly || attributesKey != _lastAttributesKey)
        {
            _base = _search!.Run(_filter, attributes, onlyCompatible);
            (_lastQuery, _lastOnly, _lastAttributesKey) = (_filter, onlyCompatible, attributesKey);
            _lastShading = _lastModel = "\0";
        }

        if (_shadingFacet == _lastShading && _modelFacet == _lastModel) return;
        (_lastShading, _lastModel) = (_shadingFacet ?? "", _modelFacet ?? "");
        Dictionary<string, int> shadings = [], models = [];
        _matches = [];
        foreach (MaterialMatch match in _base)
        {
            MaterialEntry entry = catalogue.Entries[match.Entry];
            string shading = catalogue.Kinds[entry.Kind].ShadingModel, model = catalogue.ModelOf(entry);
            bool shadingOk = _shadingFacet is null || shading == _shadingFacet, modelOk = _modelFacet is null || model == _modelFacet;
            if (modelOk) shadings[shading] = shadings.GetValueOrDefault(shading) + 1;
            if (shadingOk) models[model] = models.GetValueOrDefault(model) + 1;
            if (shadingOk && modelOk) _matches.Add(match);
        }

        _shadingFacets = [.. shadings.OrderByDescending(s => s.Value).ThenBy(s => s.Key, StringComparer.Ordinal).Select(s => (s.Key, s.Value))];
        _modelFacets = [.. models.OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase).Select(m => (m.Key, m.Value))];
        if (_picked >= 0 && !_matches.Any(m => m.Entry == _picked)) _picked = -1;
    }

    private void Header(MaterialCatalogue catalogue, string[]? attributes)
    {
        float width = ImGui.GetContentRegionAvail().X;
        ImGui.SetNextItemWidth(width - 190f);
        ImGui.InputTextWithHint("##filter", "Search materials, models and shaders   (@model  #shader)", ref _filter, 128);
        ImGui.SameLine();
        ImGui.BeginDisabled(attributes is null);
        bool only = _onlyCompatible && attributes is not null;
        if (Toggle("Only compatible", ref only, attributes is null ? "Nothing is known about the model's vertex data, so every material counts." : "Hide the materials that read vertex data the selected objects do not have.")) _onlyCompatible = only;
        ImGui.EndDisabled();
        string game = state.CatalogueGame switch { ShadedGame.Botw => "Breath of the Wild", ShadedGame.Totk => "Tears of the Kingdom", ShadedGame.Oot => "Ocarina of Time", _ => "The game" };
        int compatible = _matches.Count(m => m.Compatible);
        GeneralPage.Dim($"{game}: {_matches.Count:N0} of {catalogue.Entries.Count:N0} materials" + (attributes is null ? "." : $", {compatible:N0} can draw {SelectionLabel()}."));
        ImGui.Dummy(new Vector2(0, 6));
    }

    // A pill that is lit when on.
    private static bool Toggle(string label, ref bool on, string tip)
    {
        Vector2 size = new(ImGui.CalcTextSize(label).X + 36f, 24f), min = ImGui.GetCursorScreenPos(), max = min + size;
        bool clicked = ImGui.InvisibleButton("##toggle" + label, size);
        bool hot = ImGui.IsItemHovered();
        if (clicked) on = !on;
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, ImGui.GetColorU32(on ? (hot ? Theme.AccentHover : Theme.Accent) : hot ? Theme.ButtonHover : Theme.Button), 12f);
        Vector2 c = new(min.X + 14f, (min.Y + max.Y) / 2f);
        draw.AddCircle(c, 5f, ImGui.GetColorU32(on ? Theme.TextBright : Theme.TextDim), 12, 1.5f);
        if (on) draw.AddCircleFilled(c, 2.5f, ImGui.GetColorU32(Theme.TextBright));
        draw.AddText(new Vector2(min.X + 25f, (min.Y + max.Y) / 2f - ImGui.GetTextLineHeight() / 2f), ImGui.GetColorU32(on ? Theme.TextBright : Theme.Text), label);
        if (hot && tip.Length > 0) ImGui.SetTooltip(tip);
        return clicked;
    }

    // The left column: the shading models and the models that are left, each a row with its count; a click narrows to it and a second click lets go.
    private void Facets()
    {
        float half = (ImGui.GetContentRegionAvail().Y - 8f) * 0.4f;
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.SectionBody);
        ImGui.BeginChild("shadingFacets", new Vector2(0, half), ImGuiChildFlags.None);
        FacetHeader("Shading model", _shadingFacets.Count);
        _shadingFacet = FacetList("sh", _shadingFacets, _shadingFacet);
        ImGui.EndChild();
        ImGui.Dummy(new Vector2(0, 8));
        ImGui.BeginChild("modelFacets", new Vector2(0, 0), ImGuiChildFlags.None);
        FacetHeader("Model", _modelFacets.Count);
        _modelFacet = FacetList("mo", _modelFacets, _modelFacet);
        ImGui.EndChild();
        ImGui.PopStyleColor();
    }

    private static void FacetHeader(string title, int count)
    {
        ImGui.Dummy(new Vector2(0, 4));
        ImGui.SetCursorPosX(10f);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextBright);
        ImGui.TextUnformatted(title);
        ImGui.PopStyleColor();
        ImGui.SameLine();
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted($"  {count:N0}");
        ImGui.PopStyleColor();
        ImGui.Dummy(new Vector2(0, 4));
    }

    private static string? FacetList(string id, List<(string Name, int Count)> facets, string? current)
    {
        string? result = current;
        float width = ImGui.GetContentRegionAvail().X;
        (int first, int last, float start) = Clip(facets.Count, FacetRow);
        for (int i = first; i < last; i++)
        {
            (string name, int count) = facets[i];
            bool on = name == current;
            Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, FacetRow);
            bool clicked = ImGui.InvisibleButton($"{id}{i}", new Vector2(width, FacetRow));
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
        float nameWidth = Math.Max(160f, width * 0.36f), modelWidth = Math.Max(120f, width * 0.28f);
        ImDrawListPtr head = ImGui.GetWindowDrawList();
        Vector2 at = ImGui.GetCursorScreenPos();
        uint dim = ImGui.GetColorU32(Theme.TextDim);
        head.AddText(at + new Vector2(30f, 3f), dim, "MATERIAL");
        head.AddText(at + new Vector2(30f + nameWidth, 3f), dim, "MODEL");
        head.AddText(at + new Vector2(30f + nameWidth + modelWidth, 3f), dim, "SHADING MODEL");
        ImGui.Dummy(new Vector2(width, 22f));
        head.AddLine(new Vector2(at.X, at.Y + 21f), new Vector2(at.X + width, at.Y + 21f), ImGui.GetColorU32(Theme.Separator));
        ImGui.BeginChild("rows", new Vector2(0, 0), ImGuiChildFlags.None);
        if (_matches.Count == 0)
        {
            ImGui.Dummy(new Vector2(0, 40));
            Centered("No material matches.", Theme.TextDim, ImGui.GetContentRegionAvail().X);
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
            MaterialKind kind = catalogue.Kinds[entry.Kind];
            bool selected = _picked == match.Entry;
            Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, RowHeight);
            bool clicked = ImGui.InvisibleButton($"##e{match.Entry}", new Vector2(width, RowHeight));
            bool hot = ImGui.IsItemHovered();
            ImDrawListPtr draw = ImGui.GetWindowDrawList();
            if (selected) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = 0.85f }), 4f);
            else if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x333333)), 4f);
            else if (i % 2 == 1) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x272727)), 4f);
            float y = min.Y + (RowHeight - ImGui.GetTextLineHeight()) / 2f;
            draw.AddCircleFilled(new Vector2(min.X + 14f, min.Y + RowHeight / 2f), 4f, ImGui.GetColorU32(match.Compatible ? Good : Bad with { W = 0.75f }));
            uint text = ImGui.GetColorU32(selected ? Theme.TextBright : match.Compatible ? Theme.Text : Theme.TextDim);
            draw.AddText(new Vector2(min.X + 30f, y), text, Props.Elide(entry.Name, nameWidth - 12f));
            draw.AddText(new Vector2(min.X + 30f + nameWidth, y), ImGui.GetColorU32(selected ? Theme.TextBright : Theme.TextDim), Props.Elide(catalogue.ModelOf(entry), modelWidth - 12f));
            Pill(draw, new Vector2(min.X + 30f + nameWidth + modelWidth, min.Y + 3f), Props.Elide(kind.ShadingModel, Math.Max(40f, width - 30f - nameWidth - modelWidth - 16f)), selected ? Theme.TextBright : Theme.Text, Theme.Hex(selected ? 0x3a62a0 : 0x333333));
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

    // The right column: everything about the picked material, and the way to add it.
    private void Detail(ModelDocument document, MaterialCatalogue catalogue, string[]? attributes)
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.SectionBody);
        ImGui.BeginChild("detailBody", new Vector2(0, -92f), ImGuiChildFlags.None, ImGuiWindowFlags.None);
        if (_picked < 0 || _picked >= catalogue.Entries.Count)
        {
            ImGui.Dummy(new Vector2(0, 60));
            float room = ImGui.GetContentRegionAvail().X;
            Centered("Pick a material", Theme.TextBright, room);
            ImGui.Dummy(new Vector2(0, 4));
            Centered("to see its shader, options, textures", Theme.TextDim, room);
            Centered("and vertex data, and to add it.", Theme.TextDim, room);
            ImGui.EndChild();
            ImGui.PopStyleColor();
            ImGui.Dummy(new Vector2(0, 8));
            return;
        }

        MaterialEntry entry = catalogue.Entries[_picked];
        MaterialKind kind = catalogue.Kinds[entry.Kind];
        float width = ImGui.GetContentRegionAvail().X - 24f;
        ImGui.Dummy(new Vector2(0, 8));
        Indented(() =>
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextBright);
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
            ImGui.TextUnformatted(entry.Name);
            ImGui.PopTextWrapPos();
            ImGui.PopStyleColor();
            GeneralPage.Dim($"from {catalogue.ModelOf(entry)}");
        });

        string[] missing = attributes is null ? [] : [.. kind.Attributes.Where(a => !attributes.Contains(a))];
        ImGui.Dummy(new Vector2(0, 6));
        Indented(() => Banner(attributes is null ? "Nothing to compare: the model has no vertex data yet." : missing.Length == 0 ? $"Can draw {SelectionLabel()}" : $"Cannot draw {SelectionLabel()}: it lacks {string.Join(", ", missing)}", attributes is null ? Theme.TextDim : missing.Length == 0 ? Good : Bad, width));
        Group("Shader", () =>
        {
            Row("Shading model", kind.ShadingModel, width);
            Row("Archive", kind.Archive, width);
            Row("Used by", $"{kind.Uses:N0} {(kind.Uses == 1 ? "material" : "materials")} in the game", width);
        }, width);
        if (kind.Options.Count > 0) Group($"Options  {kind.Options.Count}", () => Pills(kind.Options.OrderBy(o => o.Key, StringComparer.Ordinal).Select(o => ($"{o.Key}  {o.Value}", Theme.Text, Theme.Hex(0x383838))), width), width);
        if (kind.Samplers.Count > 0) Group($"Textures  {kind.Samplers.Count}", () => Pills(kind.Samplers.Select(s => (s, Theme.Text, Theme.Hex(0x383838))), width), width);
        if (kind.Attributes.Count > 0)
            Group($"Vertex data  {kind.Attributes.Count}", () => Pills(kind.Attributes.Select(a => attributes is null ? (a, Theme.Text, Theme.Hex(0x383838)) : attributes.Contains(a) ? (a, Good, Theme.Hex(0x2b3d30)) : (a, Bad, Theme.Hex(0x45292b))), width), width);
        ImGui.Dummy(new Vector2(0, 8));
        ImGui.EndChild();
        ImGui.PopStyleColor();
        ImGui.Dummy(new Vector2(0, 4));
        Footer(document, catalogue, entry);
    }

    // The name to give the copy, and the button.
    private void Footer(ModelDocument document, MaterialCatalogue catalogue, MaterialEntry entry)
    {
        if (_newName.Length == 0) _newName = NewName(document, entry.Name);
        float width = ImGui.GetContentRegionAvail().X;
        ImGui.SetNextItemWidth(width);
        ImGui.InputTextWithHint("##name", "Name in this model", ref _newName, 96);
        bool taken = document.Models[0].Materials.Any(m => m.Name == _newName.Trim());
        bool blank = _newName.Trim().Length == 0;
        ImGui.BeginDisabled(blank || taken);
        ImGui.PushStyleColor(ImGuiCol.Button, Theme.Accent);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Theme.AccentHover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Theme.AccentActive);
        if (ImGui.Button("Add Material", new Vector2(width - 84f, 28f))) AddPicked(document, catalogue);
        ImGui.PopStyleColor(3);
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Close", new Vector2(76f, 28f))) ImGui.CloseCurrentPopup();
        if (taken) GeneralPage.Dim("A material of that name is already in the model.");
    }

    private void AddPicked(ModelDocument document, MaterialCatalogue catalogue)
    {
        if (_picked < 0 || _picked >= catalogue.Entries.Count) return;
        MaterialEntry entry = catalogue.Entries[_picked];
        string name = _newName.Trim().Length > 0 ? _newName.Trim() : NewName(document, entry.Name);
        if (document.Models[0].Materials.Any(m => m.Name == name)) return;
        state.Edit(new AddMaterial(0, catalogue.FileOf(entry), entry.Key, name));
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
        ImGui.Dummy(new Vector2(0, 10));
        Indented(() =>
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
            ImGui.TextUnformatted(title.ToUpperInvariant());
            ImGui.PopStyleColor();
            Vector2 at = ImGui.GetCursorScreenPos();
            ImGui.GetWindowDrawList().AddLine(at + new Vector2(0, 1), at + new Vector2(width, 1), ImGui.GetColorU32(Theme.Separator));
            ImGui.Dummy(new Vector2(0, 5));
            content();
        });
    }

    private static void Row(string label, string value, float width)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted(label);
        ImGui.PopStyleColor();
        ImGui.SameLine(104f);
        ImGui.TextUnformatted(Props.Elide(value, width - 96f));
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(value);
    }

    private static void Banner(string text, Vector4 color, float width)
    {
        Vector2 min = ImGui.GetCursorScreenPos();
        float inner = width - 20f;
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + inner);
        Vector2 size = ImGui.CalcTextSize(text, false, inner) + new Vector2(20f, 12f);
        ImGui.GetWindowDrawList().AddRectFilled(min, min + new Vector2(width, size.Y), ImGui.GetColorU32(color with { W = 0.16f }), 5f);
        ImGui.GetWindowDrawList().AddRectFilled(min, min + new Vector2(3f, size.Y), ImGui.GetColorU32(color), 2f);
        ImGui.SetCursorScreenPos(min + new Vector2(12f, 6f));
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor();
        ImGui.PopTextWrapPos();
        ImGui.SetCursorScreenPos(min + new Vector2(0, size.Y + 2f));
    }

    // Small labelled rounded boxes that fill a line and then start the next.
    private static void Pills(IEnumerable<(string Text, Vector4 Color, Vector4 Fill)> pills, float width)
    {
        Vector2 origin = ImGui.GetCursorScreenPos(), at = origin;
        float lineHeight = 22f;
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        foreach ((string text, Vector4 color, Vector4 fill) in pills)
        {
            string shown = Props.Elide(text, width - 14f);
            float w = ImGui.CalcTextSize(shown).X + 14f;
            if (at.X > origin.X && at.X + w > origin.X + width) at = new Vector2(origin.X, at.Y + lineHeight + 4f);
            Pill(draw, at, shown, color, fill);
            at.X += w + 5f;
        }

        ImGui.SetCursorScreenPos(new Vector2(origin.X, at.Y + lineHeight + 2f));
        ImGui.Dummy(Vector2.Zero);
    }

    private static void Pill(ImDrawListPtr draw, Vector2 at, string text, Vector4 color, Vector4 fill)
    {
        Vector2 size = new(ImGui.CalcTextSize(text).X + 14f, 20f);
        draw.AddRectFilled(at, at + size, ImGui.GetColorU32(fill), 10f);
        draw.AddText(at + new Vector2(7f, (size.Y - ImGui.GetTextLineHeight()) / 2f), ImGui.GetColorU32(color), text);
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

    // The vertex attributes every selected object has (all objects of the model when none is selected), or null when there is no model to judge by.
    private string[]? ShapeAttributes(ModelDocument document)
    {
        if (document.Models.Count == 0) return null;
        IEnumerable<ShapeData> shapes = state.SelectedShapes.Count > 0
            ? state.SelectedShapes.Where(s => s.Model < document.Models.Count && s.Shape < document.Models[s.Model].Shapes.Count).Select(s => document.Models[s.Model].Shapes[s.Shape])
            : document.Models[0].Shapes;
        List<IReadOnlyList<string>> sets = [.. shapes.Select(s => s.Attributes).Where(a => a.Count > 0)];
        if (sets.Count == 0) return null;
        IEnumerable<string> common = sets[0];
        foreach (IReadOnlyList<string> set in sets.Skip(1)) common = common.Intersect(set);
        return [.. common];
    }

    private string SelectionLabel() => state.SelectedShapes.Count switch { 0 => "the model's objects", 1 => "the selected object", var n => $"the {n} selected objects" };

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
