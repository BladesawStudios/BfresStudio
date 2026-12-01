using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Reads the mouse and keyboard over the viewport and hands them to the navigation style the settings choose.</summary>
/// <remarks>
/// The style (Blender or Unity) decides what each button and modifier does; this class only turns ImGui's state into a <see cref="NavigationInput"/> and handles the keys both styles share.
/// The numpad snaps to the axis views (Ctrl for the opposite side), 5 switches the lens, Home resets the view and F frames the model, or the selected shape. Keys act only while the
/// pointer is over the viewport, so typing into a field never moves the camera. WASD, Q and E fly the camera while the right button is held in the Unity style.
/// </remarks>
public sealed class ViewportNavigation(StudioState state)
{
    public void Update(bool hovered, bool dragging, float viewportHeight)
    {
        ImGuiIOPtr io = ImGui.GetIO();
        OrbitCamera camera = state.Camera;
        INavigationStyle style = NavigationStyles.For(state.Settings.Navigation);
        MouseButtons buttons = (ImGui.IsMouseDown(ImGuiMouseButton.Left) ? MouseButtons.Left : 0) | (ImGui.IsMouseDown(ImGuiMouseButton.Middle) ? MouseButtons.Middle : 0)
            | (ImGui.IsMouseDown(ImGuiMouseButton.Right) ? MouseButtons.Right : 0);
        KeyModifiers modifiers = (io.KeyShift ? KeyModifiers.Shift : 0) | (io.KeyCtrl ? KeyModifiers.Ctrl : 0) | (io.KeyAlt ? KeyModifiers.Alt : 0);
        NavigationInput input = new(io.MouseDelta, io.MouseWheel, buttons, modifiers, Vector3.Zero, viewportHeight, io.DeltaTime, hovered, dragging);
        if (style.WantsFlyKeys(input)) input = input with { Fly = FlyAxes() };
        style.Apply(camera, input, state.Settings);
        state.Window.CameraDragging = dragging && (input.Has(MouseButtons.Middle) || input.Has(MouseButtons.Right) || (input.Has(KeyModifiers.Alt) && input.Has(MouseButtons.Left)));
        camera.Tick(io.DeltaTime);
        if (hovered) Keys(camera, io.KeyCtrl);
    }

    private static Vector3 FlyAxes() => new(Axis(ImGuiKey.D, ImGuiKey.A), Axis(ImGuiKey.E, ImGuiKey.Q), Axis(ImGuiKey.W, ImGuiKey.S));

    private static float Axis(ImGuiKey positive, ImGuiKey negative) => (ImGui.IsKeyDown(positive) ? 1f : 0f) - (ImGui.IsKeyDown(negative) ? 1f : 0f);

    private void Keys(OrbitCamera camera, bool opposite)
    {
        if (ImGui.IsKeyPressed(ImGuiKey.Keypad1)) camera.Snap(opposite ? ViewPreset.Back : ViewPreset.Front);
        if (ImGui.IsKeyPressed(ImGuiKey.Keypad3)) camera.Snap(opposite ? ViewPreset.Left : ViewPreset.Right);
        if (ImGui.IsKeyPressed(ImGuiKey.Keypad7)) camera.Snap(opposite ? ViewPreset.Bottom : ViewPreset.Top);
        if (ImGui.IsKeyPressed(ImGuiKey.Keypad5)) camera.Orthographic = !camera.Orthographic;
        if (ImGui.IsKeyPressed(ImGuiKey.Home)) camera.Reset();
        if (ImGui.IsKeyPressed(ImGuiKey.F, false) && !ImGui.IsMouseDown(ImGuiMouseButton.Right)) FrameModel();
    }

    private void FrameModel()
    {
        if (state.Document is not { } document) return;
        (Vector3 min, Vector3 max) = state.Selection.Shape is { } s ? (document.Models[s.Model].Shapes[s.Shape].Min, document.Models[s.Model].Shapes[s.Shape].Max) : document.Bounds;
        state.Camera.Frame((min + max) / 2f, MathF.Max((max - min).Length() / 2f, 0.01f));
    }
}
