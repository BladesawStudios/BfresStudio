using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Materials tab's section of shader parameters: every number the material gives its shader, each in controls to change it.</summary>
/// <remarks>A filter narrows the list by name. A change becomes an edit when the drag or the typing ends.</remarks>
internal sealed class MaterialParameters(StudioState state)
{
    private readonly SettingDraft _draft = new();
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
            string key = $"{at.Model}.{at.Material}.{parameter.Name}";
            ImGui.PushID(key);
            if (SettingFields.Draw(_draft.Shown(key, parameter)) is { } changed) _draft.Hold(key, changed);
            if (_draft.Take(key, parameter) is { } finished) state.Edit(new SetMaterialSetting(at.Model, at.Material, false, finished));
            ImGui.PopID();
        }
    }
}
