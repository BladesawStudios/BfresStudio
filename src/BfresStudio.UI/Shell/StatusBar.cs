using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The strip along the bottom edge: the latest message, or else the controls of the chosen navigation style, on the left and the frame rate and graphics driver on the right.</summary>
/// <remarks>The driver name is given at construction; the frame rate is the one ImGui measures.</remarks>
public sealed class StatusBar(StudioState state, string renderer)
{

    public void Draw(Rect rect)
    {
        Area.Begin("Status Bar", rect, Theme.Gap, 0f);
        ImGui.SetCursorPos(new Vector2(10, 4));
        ImGui.PushStyleColor(ImGuiCol.Text, state.Message is null ? Theme.TextDim : Theme.Text);
        ImGui.TextUnformatted(ShadedNote() ?? state.Message ?? NavigationBindings.Hint(state.Settings.Navigation));
        string right = $"{renderer}    {ImGui.GetIO().Framerate:0} fps";
        ImGui.SameLine(rect.Width - ImGui.CalcTextSize(right).X - 10);
        ImGui.TextUnformatted(right);
        ImGui.PopStyleColor();
        Area.End();
    }

    // While the Shaded mode is chosen, what the game renderer is doing or why it cannot draw yet takes the place of the controls hint.
    private string? ShadedNote() => state.Viewport.Mode == RenderMode.Shaded && state.Shaded is { Status.Length: > 0 } shaded ? shaded.Status : null;
}
