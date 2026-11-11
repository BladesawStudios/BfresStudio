using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The central area: a header, the rendered scene and the navigation gizmo.</summary>
/// <remarks>
/// The scene is rendered each frame at the size of the area's body and drawn as an image with the area's rounded bottom corners. One invisible button covers the image, so a drag that
/// starts on it keeps moving the camera when the pointer leaves it. The gizmo has priority over the image for the mouse.
/// </remarks>
public sealed class ViewportPanel(StudioState state, ViewportRenderer renderer)
{
    private readonly ViewportHeader _header = new(state);
    private readonly ViewportNavigation _navigation = new(state);
    private readonly NavigationGizmo _gizmo = new();

    public void Draw(Rect rect)
    {
        Area.Begin("Viewport", rect, Theme.Area);
        _header.Draw(rect.Width);

        Vector2 origin = ImGui.GetWindowPos() + new Vector2(0, Theme.HeaderHeight + 1f);
        Vector2 size = new(rect.Width, rect.Height - Theme.HeaderHeight - 1f);
        uint texture = renderer.Render(state.Camera, state.Viewport, state.Selected, state.Shaded, (int)size.X, (int)size.Y);

        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddImageRounded((IntPtr)texture, origin, origin + size, new Vector2(0, 1), new Vector2(1, 0), 0xFFFFFFFF, Theme.AreaRounding, ImDrawFlags.RoundCornersBottom);

        if (state.Viewport.Mode == RenderMode.Shaded && state.Shaded is { Busy: true } shaded)
            BusyCard.Draw(draw, new Rect(origin.X, origin.Y, size.X, size.Y), shaded.Activity, shaded.Status, shaded.Progress);

        ImGui.SetCursorScreenPos(origin);
        ImGui.InvisibleButton("##scene", size, ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonMiddle | ImGuiButtonFlags.MouseButtonRight);
        bool hovered = ImGui.IsItemHovered(), dragging = ImGui.IsItemActive();
        bool overGizmo = _gizmo.Draw(draw, new Rect(origin.X, origin.Y, size.X, size.Y), state.Camera);
        _navigation.Update(hovered && !overGizmo, dragging, size.Y);
        Area.End();
    }
}
