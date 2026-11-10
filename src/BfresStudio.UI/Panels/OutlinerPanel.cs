using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The area at the left that lists what is open, like Blender's outliner.</summary>
/// <remarks>Nothing can be opened yet, so it shows its empty state under a header like every other area.</remarks>
public sealed class OutlinerPanel
{
    public void Draw(Rect rect)
    {
        Area.Begin("Outliner", rect, Theme.Area);
        Area.BeginHeader();
        ImGui.PushFont(Fonts.Strong);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Outliner");
        ImGui.PopFont();
        Area.EndHeader();

        Area.BeginBody("outliner body");
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted("Nothing is open.");
        ImGui.PopStyleColor();
        Area.EndBody();
        Area.End();
    }
}
