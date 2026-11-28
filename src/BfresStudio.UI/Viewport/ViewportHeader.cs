using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The header strip of the viewport: the View menu on the left; on the right the overlays popover and the shading styles as a row of sphere icons.</summary>
/// <remarks>It edits the camera and the viewport settings in the state, and the view entries show the numpad key that does the same. The lens is a checked entry of the View menu, as in Blender.</remarks>
public sealed class ViewportHeader(StudioState state)
{
    private const float OverlaysWidth = 46f, ShadingWidth = 32f * 4f, Gap = 8f;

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
            bool ortho = state.Camera.Orthographic;
            if (ImGui.MenuItem("Orthographic", "Numpad 5", ortho)) state.Camera.Orthographic = !ortho;
            ImGui.Separator();
            if (ImGui.MenuItem("Reset View", "Home")) state.Camera.Reset();
            HeaderMenu.End();
        }

        // The right-hand group, as in Blender: the overlays popover, then the shading styles as one row of icons.
        ImGui.SameLine(Math.Max(ImGui.GetCursorPosX() + 12f, areaWidth - OverlaysWidth - ShadingWidth - Gap - 12f));
        OverlaysButton();
        ImGui.SameLine(0, Gap);
        RenderMode mode = state.Viewport.Mode;
        ImGui.PushID("shading");
        if (Props.ShadingStrip(ref mode)) state.Viewport.Mode = mode;
        ImGui.PopID();

        Area.EndHeader();
    }

    internal static string Label(RenderMode mode) => mode switch
    {
        RenderMode.Wireframe => "Wireframe",
        RenderMode.Clay => "Clay: grey and lit",
        RenderMode.Textured => "Approximated: the game's look, light on the graphics card",
        _ => "Decompiled: the game's own shaders, the more accurate view and an expensive one",
    };

    // An icon button with a chevron that opens the overlay toggles under it.
    private void OverlaysButton()
    {
        Vector2 min = ImGui.GetCursorScreenPos(), size = new(OverlaysWidth, ImGui.GetFrameHeight());
        bool open = ImGui.IsPopupOpen("overlays");
        if (ImGui.InvisibleButton("##overlays", size)) ImGui.OpenPopup("overlays");
        bool hot = ImGui.IsItemHovered();
        if (hot && !open) ImGui.SetTooltip("Overlays");
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, min + size, ImGui.GetColorU32(open ? Theme.ButtonActive : hot ? Theme.ButtonHover : Theme.Button), Theme.WidgetRounding);
        Icons.Overlays(draw, min + new Vector2(17f, size.Y / 2f), ImGui.GetColorU32(Theme.Text));
        Icons.Chevron(draw, min + new Vector2(OverlaysWidth - 11f, size.Y / 2f), ImGui.GetColorU32(Theme.TextDim));
        ImGui.SetNextWindowPos(new Vector2(min.X + OverlaysWidth - 150f, min.Y + size.Y + 3f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10, 8));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 6));
        if (ImGui.BeginPopup("overlays"))
        {
            ImGui.TextDisabled("Viewport Overlays");
            ImGui.Separator();
            bool grid = state.Viewport.ShowGrid, axes = state.Viewport.ShowAxes;
            if (ImGui.Checkbox("Grid", ref grid)) state.Viewport.ShowGrid = grid;
            if (ImGui.Checkbox("Axes", ref axes)) state.Viewport.ShowAxes = axes;
            bool skeleton = state.Viewport.ShowSkeleton;
            if (ImGui.Checkbox("Skeleton", ref skeleton)) state.Viewport.ShowSkeleton = skeleton;
            ImGui.EndPopup();
        }

        ImGui.PopStyleVar(2);
    }

    private void View(string name, string shortcut, ViewPreset preset)
    {
        if (ImGui.MenuItem(name, shortcut)) state.Camera.Snap(preset);
    }
}
