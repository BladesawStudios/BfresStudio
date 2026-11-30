using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A list of the values a setting that chooses a shader can be changed to, with what else each change brings said beside it.</summary>
/// <remarks>The value held now heads the list. A setting with nothing to change to is written out, with a tooltip saying why.</remarks>
internal static class AlternativeCombo
{
    private const float RightInset = 8f;

    // The alternative picked this frame, or null. A setting that does not choose the shader, or is not known yet, is given as null.
    public static ShaderAlternative? Draw(string label, string current, ShaderSetting? setting, string none)
    {
        string held = setting?.Shown(current) ?? current;
        if (setting is not { Alternatives.Count: > 0 })
        {
            Fixed(label, held, none);
            return null;
        }

        ShaderAlternative? picked = null;
        SettingRow.Beside(label);
        ImGui.PushID(label);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - RightInset);
        if (ImGui.BeginCombo("##choice", held))
        {
            ImGui.Selectable(held + "##current", true);
            foreach (ShaderAlternative alternative in setting.Alternatives)
            {
                if (ImGui.Selectable(setting.Label(alternative) + "##" + alternative.Value)) picked = alternative;
                if (alternative.Others.Length > 0 && ImGui.IsItemHovered()) ImGui.SetTooltip("Also changes\n" + alternative.Others);
            }

            ImGui.EndCombo();
        }

        ImGui.PopID();
        return picked;
    }

    // A value that cannot be changed, dim, saying why when pointed at.
    public static void Fixed(string label, string value, string why)
    {
        SettingRow.Beside(label);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted(Props.Elide(value, ImGui.GetContentRegionAvail().X - RightInset));
        ImGui.PopStyleColor();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"{value}\n\n{why}");
    }
}
