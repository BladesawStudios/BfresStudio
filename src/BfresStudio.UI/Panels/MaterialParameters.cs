using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Materials tab's section of shader parameters: every number the material gives its shader, each in controls to change it.</summary>
/// <remarks>A filter narrows the list by name. A value shows in the shaded view as it is dragged or typed, and becomes an edit when that ends (<see cref="SettingDraft"/>).</remarks>
internal sealed class MaterialParameters(StudioState state)
{
    private string _filter = "";

    public void Draw(MaterialData material, MaterialSelection at)
    {
        IReadOnlyList<MaterialSetting> parameters = material.Parameters ?? [];
        using Section section = Section.Begin($"Parameters ({parameters.Count})###parameters", false);
        if (!section.Open) return;
        if (parameters.Count == 0) GeneralPage.Dim("No shader parameters.");
        else ImGui.InputTextWithHint("##parameter filter", "Filter", ref _filter, 64);
        foreach (MaterialSetting parameter in parameters)
        {
            if (!parameter.Name.Contains(_filter, StringComparison.OrdinalIgnoreCase)) continue;
            ImGui.PushID($"{at.Model}.{at.Material}.{parameter.Name}");
            if (SettingFields.Draw(state.Draft.Shown(at, false, parameter)) is { } changed) state.Draft.Hold(at, false, changed);
            ImGui.PopID();
        }
    }
}
