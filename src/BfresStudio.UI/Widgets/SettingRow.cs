using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The two ways a material setting is laid out: its name beside one control, or on a line of its own above several.</summary>
/// <remarks>The names the shaders and the engine use are long and often differ only at their ends, so they are given more room than the labels of other properties.</remarks>
internal static class SettingRow
{
    private const float NameShare = 0.6f;

    // The name beside the control that comes next.
    public static void Beside(string name) => Props.Row(name, MathF.Max(Theme.LabelWidth, ImGui.GetContentRegionAvail().X * NameShare));

    // The name alone; what comes next goes below it.
    public static void Above(string name)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted(Props.Elide(name, ImGui.GetContentRegionAvail().X));
        ImGui.PopStyleColor();
    }
}
