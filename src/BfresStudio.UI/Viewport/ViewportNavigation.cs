using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Turns the mouse and keyboard over the viewport into camera movement.</summary>
/// <remarks>
/// Middle mouse orbits, with Shift it pans and with Ctrl it zooms; Alt with the left button orbits for a mouse without a middle button. The wheel zooms. The numpad keys snap to the axis
/// views (with Ctrl for the opposite side), 5 switches the lens and Home resets the view. Keys act only while the pointer is over the viewport, so typing into a field never moves the camera.
/// </remarks>
public sealed class ViewportNavigation
{
    private const float OrbitPerPixel = 0.0085f, ZoomPerPixel = 0.045f;

    public void Update(OrbitCamera camera, bool hovered, bool dragging, float viewportHeight)
    {
        ImGuiIOPtr io = ImGui.GetIO();
        if (dragging) Drag(camera, io, viewportHeight);
        if (!hovered) return;
        if (io.MouseWheel != 0f) camera.Zoom(io.MouseWheel);
        Keys(camera, io.KeyCtrl);
    }

    private static void Drag(OrbitCamera camera, ImGuiIOPtr io, float viewportHeight)
    {
        Vector2 delta = io.MouseDelta;
        bool middle = ImGui.IsMouseDown(ImGuiMouseButton.Middle), altLeft = io.KeyAlt && ImGui.IsMouseDown(ImGuiMouseButton.Left);
        if (!middle && !altLeft) return;
        if (io.KeyCtrl) camera.Zoom(-delta.Y * ZoomPerPixel);
        else if (io.KeyShift) camera.Pan(delta.X, delta.Y, viewportHeight);
        else camera.Orbit(-delta.X * OrbitPerPixel, delta.Y * OrbitPerPixel);
    }

    private static void Keys(OrbitCamera camera, bool opposite)
    {
        if (ImGui.IsKeyPressed(ImGuiKey.Keypad1)) camera.Snap(opposite ? ViewPreset.Back : ViewPreset.Front);
        if (ImGui.IsKeyPressed(ImGuiKey.Keypad3)) camera.Snap(opposite ? ViewPreset.Left : ViewPreset.Right);
        if (ImGui.IsKeyPressed(ImGuiKey.Keypad7)) camera.Snap(opposite ? ViewPreset.Bottom : ViewPreset.Top);
        if (ImGui.IsKeyPressed(ImGuiKey.Keypad5)) camera.Orthographic = !camera.Orthographic;
        if (ImGui.IsKeyPressed(ImGuiKey.Home)) camera.Reset();
    }
}
