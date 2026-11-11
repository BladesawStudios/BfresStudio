using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that lists every material of the game's models, to pick one to add to the open model.</summary>
/// <remarks>
/// Each row is one material with the model it comes from. What is typed narrows the list (see <see cref="MaterialSearch"/>): words match the material's name, its model, and its shader; <c>@Link</c> looks in model names only.
/// Materials whose shader reads vertex data the selected objects lack are marked and sorted last (or hidden). The model list on the left filters to one model with a click. The whole list is kept, drawn by clipping to the rows in view.
/// </remarks>
public sealed class AddMaterialPicker(StudioState state)
{
    private const string Title = "Add Material";
    private string _filter = "";
    private string _lastQuery = "\0";
    private bool _wantOpen, _onlyCompatible, _lastOnly;
    private MaterialCatalogue? _searched;
    private MaterialSearch? _search;
    private IReadOnlyList<MaterialMatch> _matches = [];
    private IReadOnlyList<(string Model, int Materials)> _models = [];
    private string? _lastAttributesKey;
    private int _picked = -1;
    private string _newName = "";

    public void Open()
    {
        _wantOpen = true;
        _picked = -1;
        _lastQuery = "\0";
    }

    public void Draw()
    {
        if (_wantOpen)
        {
            ImGui.OpenPopup(Title);
            _wantOpen = false;
        }

        ImGui.SetNextWindowSize(new Vector2(900, 560), ImGuiCond.Appearing);
        bool open = true;
        if (!ImGui.BeginPopupModal(Title, ref open)) return;
        if (state.Document is not { } document)
        {
            ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
            return;
        }

        if (state.Catalogue is not { } catalogue)
        {
            GeneralPage.Dim(state.CatalogueStatus ?? "The game's materials have not been read: add the game's romfs folder in Preferences.");
        }
        else
        {
            if (!ReferenceEquals(_searched, catalogue))
            {
                _searched = catalogue;
                _search = new MaterialSearch(catalogue);
                _lastQuery = "\0";
            }

            string[]? attributes = ShapeAttributes(document);
            ImGui.SetNextItemWidth(-230);
            ImGui.InputTextWithHint("##filter", "Search: material, model, shader...  (@model, #shader)", ref _filter, 128);
            ImGui.SameLine();
            ImGui.Checkbox("Only compatible", ref _onlyCompatible);
            string attributesKey = attributes is null ? "" : string.Join(',', attributes);
            if (_filter != _lastQuery || _onlyCompatible != _lastOnly || attributesKey != _lastAttributesKey)
            {
                _matches = _search!.Run(_filter, attributes, _onlyCompatible);
                _models = _search.Models(_filter);
                (_lastQuery, _lastOnly, _lastAttributesKey) = (_filter, _onlyCompatible, attributesKey);
            }

            int compatible = _matches.Count(m => m.Compatible);
            GeneralPage.Dim($"{_matches.Count:N0} of {catalogue.Entries.Count:N0} materials from {_models.Count:N0} models" + (attributes is null ? "." : $", {compatible:N0} compatible with {SelectionLabel()}."));

            float side = 230;
            ImGui.BeginChild("models", new Vector2(side, -78), ImGuiChildFlags.Border);
            DrawModels();
            ImGui.EndChild();
            ImGui.SameLine();
            ImGui.BeginChild("materials", new Vector2(0, -78), ImGuiChildFlags.Border);
            DrawMaterials(catalogue);
            ImGui.EndChild();
            DrawFooter(document, catalogue);
        }

        if (ImGui.Button("Close")) ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
    }

    // Clicking a model puts "@name" in the search; clicking it again clears it.
    private void DrawModels()
    {
        (int first, int last, float row, float top) = Visible(_models.Count);
        {
            for (int i = first; i < last; i++)
            {
                (string model, int count) = _models[i];
                string token = "@" + model;
                bool on = _filter.Split(' ').Contains(token);
                if (ImGui.Selectable($"{model}  ({count})##m{i}", on)) _filter = on ? string.Join(' ', _filter.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w != token)) : (_filter.Trim() + " " + token).Trim();
            }

        }

        EndVisible(_models.Count, row, top);
    }

    private void DrawMaterials(MaterialCatalogue catalogue)
    {
        (int first, int last, float row, float top) = Visible(_matches.Count);
        {
            for (int i = first; i < last; i++)
            {
                MaterialMatch match = _matches[i];
                MaterialEntry entry = catalogue.Entries[match.Entry];
                MaterialKind kind = catalogue.Kinds[entry.Kind];
                bool selected = _picked == match.Entry;
                if (!match.Compatible) ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
                if (ImGui.Selectable($"{entry.Name}   -   {catalogue.ModelOf(entry)}##e{match.Entry}", selected, ImGuiSelectableFlags.AllowDoubleClick))
                {
                    if (_picked != match.Entry) _newName = "";
                    _picked = match.Entry;
                }

                if (!match.Compatible) ImGui.PopStyleColor();
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip($"{kind.Summary}\nsamplers: {string.Join(", ", kind.Samplers)}\nvertex data: {string.Join(", ", kind.Attributes)}" + (match.Compatible ? "" : "\nThe selected objects lack some of this vertex data."));
            }

        }

        EndVisible(_matches.Count, row, top);
    }

    // Only the rows in view are drawn: the cursor jumps over the rows above and, at the end, below, so the scroll bar still spans the whole list.
    private static (int First, int Last, float Row, float Top) Visible(int count)
    {
        float row = ImGui.GetTextLineHeightWithSpacing(), top = ImGui.GetCursorPosY();
        int first = Math.Max(0, (int)(ImGui.GetScrollY() / row) - 1);
        int last = Math.Min(count, first + (int)(ImGui.GetWindowHeight() / row) + 3);
        ImGui.SetCursorPosY(top + first * row);
        return (first, last, row, top);
    }

    private static void EndVisible(int count, float row, float top)
    {
        ImGui.SetCursorPosY(top + count * row);
        ImGui.Dummy(Vector2.Zero);
    }

    private void DrawFooter(ModelDocument document, MaterialCatalogue catalogue)
    {
        if (_picked < 0 || _picked >= catalogue.Entries.Count)
        {
            GeneralPage.Dim("Pick a material to copy it into the model. Its textures keep the names they have in its model.");
            return;
        }

        MaterialEntry entry = catalogue.Entries[_picked];
        if (_newName.Length == 0) _newName = NewName(document, entry.Name);
        GeneralPage.Dim($"{catalogue.Kinds[entry.Kind].Summary}  from {catalogue.ModelOf(entry)}");
        ImGui.SetNextItemWidth(320);
        ImGui.InputText("Name", ref _newName, 96);
        ImGui.SameLine();
        bool taken = document.Models[0].Materials.Any(m => m.Name == _newName.Trim());
        ImGui.BeginDisabled(_newName.Trim().Length == 0 || taken);
        if (ImGui.Button("Add Material"))
        {
            state.Edit(new AddMaterial(0, catalogue.FileOf(entry), entry.Key, _newName.Trim()));
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndDisabled();
        if (taken) { ImGui.SameLine(); GeneralPage.Dim("already used"); }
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
