using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The strip along the bottom edge: the mouse controls of the viewport on the left and the frame rate and graphics driver on the right.</summary>
/// <remarks>The driver name is given at construction; the frame rate is the one ImGui measures.</remarks>
public sealed class StatusBar(string renderer)
{
    private const string Hints = "Middle Mouse  Orbit      Shift + Middle Mouse  Pan      Wheel  Zoom      Numpad 1 / 3 / 7  Front / Right / Top      Numpad 5  Perspective / Orthographic";

    public void Draw(Rect rect)
    {
        Area.Begin("Status Bar", rect, Theme.Gap, 0f);
        ImGui.SetCursorPos(new Vector2(10, 4));
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted(Hints);
        string right = $"{renderer}    {ImGui.GetIO().Framerate:0} fps";
        ImGui.SameLine(rect.Width - ImGui.CalcTextSize(right).X - 10);
        ImGui.TextUnformatted(right);
        ImGui.PopStyleColor();
        Area.End();
    }
}
