using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A file's path on a line of its own, dim.</summary>
/// <remarks>One too long for the line is cut from the left, since its end is what tells files apart, and shows whole in a tooltip.</remarks>
internal static class FilePath
{
    public static void Draw(string path)
    {
        string shown = Props.Fit(path, ImGui.GetContentRegionAvail().X - Props.RightInset);
        GeneralPage.Dim(shown);
        if (shown != path && ImGui.IsItemHovered()) Tooltip.Show(path);
    }
}
