using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The header strip of the viewport: the View menu, the render mode menu, the lens switch and the overlays menu.</summary>
/// <remarks>It edits the camera and the viewport settings in the state. The overlays menu is right-aligned, as in Blender, and the view entries show the numpad key that does the same.</remarks>
public sealed class ViewportHeader(StudioState state)
{
    public void Draw(float areaWidth)
    {
        Area.BeginHeader();
        if (HeaderMenu.Begin("View"))
        {
            View("Front", "Numpad 1", ViewPreset.Front);
            View("Back", "Ctrl Numpad 1", ViewPreset.Back);
            View("Right", "Numpad 3", ViewPreset.Right);
            View("Left", "Ctrl Numpad 3", ViewPreset.Left);
            View("Top", "Numpad 7", ViewPreset.Top);
            View("Bottom", "Ctrl Numpad 7", ViewPreset.Bottom);
            ImGui.Separator();
            if (ImGui.MenuItem("Reset View", "Home")) state.Camera.Reset();
            HeaderMenu.End();
        }

        ImGui.SameLine();
        if (HeaderMenu.Begin(state.Viewport.Mode.ToString()))
        {
            foreach (RenderMode mode in Enum.GetValues<RenderMode>())
                if (ImGui.MenuItem(Label(mode), null, state.Viewport.Mode == mode)) state.Viewport.Mode = mode;
            HeaderMenu.End();
        }

        ImGui.SameLine();
        string lens = state.Camera.Orthographic ? "Orthographic" : "Perspective";
        if (ImGui.Button(lens + "##lens", new Vector2(ImGui.CalcTextSize("Orthographic").X + 20f, ImGui.GetFrameHeight()))) state.Camera.Orthographic = !state.Camera.Orthographic;

        float menuWidth = ImGui.CalcTextSize("Overlays").X + 16f + 22f;
        ImGui.SameLine(areaWidth - menuWidth - 8f);
        if (HeaderMenu.Begin("Overlays"))
        {
            bool grid = state.Viewport.ShowGrid, axes = state.Viewport.ShowAxes;
            if (ImGui.Checkbox("Grid", ref grid)) state.Viewport.ShowGrid = grid;
            if (ImGui.Checkbox("Axes", ref axes)) state.Viewport.ShowAxes = axes;
            HeaderMenu.End();
        }

        Area.EndHeader();
    }

    internal static string Label(RenderMode mode) => mode switch
    {
        RenderMode.Textured => "Textured (approximate)",
        RenderMode.Shaded => "Shaded (game shaders)",
        _ => mode.ToString(),
    };

    private void View(string name, string shortcut, ViewPreset preset)
    {
        if (ImGui.MenuItem(name, shortcut)) state.Camera.Snap(preset);
    }
}
