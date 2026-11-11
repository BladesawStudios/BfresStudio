using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that lists every kind of material the game has, to pick one to add to the open model.</summary>
/// <remarks>The list is filtered by what is typed (shading model, option, sampler or the example's name) and sorted with the most used kinds first. Choosing one adds a copy of the game's example under a new name.</remarks>
public sealed class AddMaterialPicker(StudioState state)
{
    private const string Title = "Add Material";
    private string _filter = "";
    private bool _wantOpen;

    public void Open() => _wantOpen = true;

    public void Draw()
    {
        if (_wantOpen)
        {
            ImGui.OpenPopup(Title);
            _wantOpen = false;
        }

        ImGui.SetNextWindowSize(new Vector2(640, 460), ImGuiCond.Appearing);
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
            ImGui.SetNextItemWidth(-1);
            ImGui.InputTextWithHint("##filter", "Filter by shading model, option, sampler or example", ref _filter, 128);
            GeneralPage.Dim($"{catalogue.Kinds.Count:N0} kinds of material in the game. A copy of the example is added; its textures keep the names they have there.");
            ImGui.BeginChild("kinds", new Vector2(0, -34), ImGuiChildFlags.Border);
            string[] words = _filter.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int shown = 0;
            foreach (MaterialKind kind in catalogue.Kinds.OrderByDescending(k => k.Uses).ThenBy(k => k.Id, StringComparer.Ordinal))
            {
                string haystack = $"{kind.ShadingModel} {kind.Summary} {string.Join(' ', kind.Samplers)} {kind.ExampleName}";
                if (!words.All(w => haystack.Contains(w, StringComparison.OrdinalIgnoreCase))) continue;
                if (++shown > 400) break;
                ImGui.PushID(kind.Id);
                if (ImGui.Selectable($"{kind.Summary}##row", false, ImGuiSelectableFlags.None, new Vector2(0, 0)))
                {
                    state.Edit(new AddMaterial(0, kind, NewName(document, kind)));
                    ImGui.CloseCurrentPopup();
                }

                if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{kind.Uses:N0} materials, for instance {kind.ExampleName}\nsamplers: {string.Join(", ", kind.Samplers)}");
                ImGui.PopID();
            }

            if (shown == 0) GeneralPage.Dim("No kind matches.");
            ImGui.EndChild();
        }

        if (ImGui.Button("Close")) ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
    }

    // The example's name with a number, taken until nothing in the model has it.
    private static string NewName(ModelDocument document, MaterialKind kind)
    {
        HashSet<string> taken = [.. document.Models[0].Materials.Select(m => m.Name)];
        string stem = kind.ExampleName;
        for (int n = 1; ; n++)
        {
            string name = $"{stem}_{n}";
            if (!taken.Contains(name)) return name;
        }
    }
}
