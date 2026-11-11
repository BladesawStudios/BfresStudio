using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The header strip of the viewport: the View menu and the lens switch on the left, the shading style buttons and the overlays menu on the right.</summary>
/// <remarks>It edits the camera and the viewport settings in the state. The overlays menu is right-aligned, as in Blender, and the view entries show the numpad key that does the same.</remarks>
public sealed class ViewportHeader(StudioState state)
{
    private static readonly string[] Lenses = ["Persp", "Ortho"];
    private static readonly string[] Shadings = ["Wire", "Clay", "Textured", "Shaded"];
    private static readonly string[] Tips = ["Wireframe", "Clay: grey and lit", "Textured (approximate): albedo textures", "Shaded: the game's own shaders"];

    public void Draw(float areaWidth)
    {
        Area.BeginHeader();
        if (HeaderMenu.Begin("View", flat: true))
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

        // The lens is a joined pair of buttons, as the shading styles are: the one in use is lit.
        ImGui.SameLine();
        int lens = state.Camera.Orthographic ? 1 : 0;
        ImGui.PushID("lens");
        if (Props.Strip(Props.StripWidth(Lenses), ref lens, Lenses, ["Perspective view", "Orthographic view"])) state.Camera.Orthographic = lens == 1;
        ImGui.PopID();

        // On the right, as in Blender: the shading style as one row of buttons, then the overlays menu.
        float overlays = ImGui.CalcTextSize("Overlays").X + 16f + 22f, strip = Props.StripWidth(Shadings);
        float left = ImGui.GetCursorPosX() + 12f;
        ImGui.SameLine(Math.Max(left, areaWidth - overlays - strip - 16f));
        int mode = (int)state.Viewport.Mode;
        ImGui.PushID("shading");
        if (Props.Strip(strip, ref mode, Shadings, Tips)) state.Viewport.Mode = (RenderMode)mode;
        ImGui.PopID();

        ImGui.SameLine();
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
