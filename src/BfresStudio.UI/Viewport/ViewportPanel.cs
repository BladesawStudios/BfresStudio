using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The central area: a header, the rendered scene and the navigation gizmo.</summary>
/// <remarks>
/// The scene is rendered each frame at the size of the area's body and drawn as an image with the area's rounded bottom corners. One invisible button covers the image, so a drag that
/// starts on it keeps moving the camera when the pointer leaves it. The gizmo has priority over the image for the mouse. While a clip is loaded the scene, and what a click picks, are in its pose.
/// </remarks>
public sealed class ViewportPanel(StudioState state, ViewportRenderer renderer)
{
    private readonly ViewportHeader _header = new(state);
    private readonly TabStrip _tabs = new(state);
    private readonly ViewportNavigation _navigation = new(state);
    private readonly NavigationGizmo _gizmo = new();

    public void Draw(Rect rect)
    {
        Area.Begin("Viewport", rect, Theme.Area);
        _header.Draw(rect.Width);

        // The tabs sit between the header and the scene, so they never meet the area's rounded corners.
        float strip = TabStrip.Shown(state) ? TabStrip.Height : 0f;
        if (strip > 0f) _tabs.Draw(ImGui.GetWindowPos() + new Vector2(0, Theme.HeaderHeight + 1f), rect.Width);
        Vector2 origin = ImGui.GetWindowPos() + new Vector2(0, Theme.HeaderHeight + 1f + strip);
        Vector2 size = new(rect.Width, rect.Height - Theme.HeaderHeight - 1f - strip);
        // The scene is rendered in the pixels it is shown in, which are more than its units when the interface is scaled up.
        float pixels = ImGui.GetIO().DisplayFramebufferScale.X;
        _pose = state.Animations.Pose(state.Document);
        renderer.Pose(_pose);
        state.Shaded?.Pose(_pose);
        uint texture = renderer.Render(state.Camera, state.Viewport, state.Selection.Shapes, state.Visibility.HiddenMaterials, state.Selection.Bone, state.Shaded, (int)(size.X * pixels), (int)(size.Y * pixels), state.Visibility.ViewHiddenShapes, state.Game);

        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddImageRounded((IntPtr)texture, origin, origin + size, new Vector2(0, 1), new Vector2(1, 0), 0xFFFFFFFF, Theme.AreaRounding, ImDrawFlags.RoundCornersBottom);

        Rect scene = new(origin.X, origin.Y, size.X, size.Y);
        if (state.Opening is { } file) BusyCard.Draw(draw, scene, "Opening model", file, -1f);
        else if (state.Viewport.Mode == RenderMode.Shaded && state.Shaded is { Busy: true } shaded) BusyCard.Draw(draw, scene, shaded.Activity, shaded.Status, shaded.Progress);

        ImGui.SetCursorScreenPos(origin);
        ImGui.InvisibleButton("##scene", size, ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonMiddle | ImGuiButtonFlags.MouseButtonRight);
        bool hovered = ImGui.IsItemHovered(), dragging = ImGui.IsItemActive();
        bool overGizmo = _gizmo.Draw(draw, scene, state.Camera);
        _navigation.Update(hovered && !overGizmo, dragging, size.Y);
        ClickToPick(origin, size, hovered && !overGizmo);
        if (dragging && ImGui.IsMouseDown(ImGuiMouseButton.Right) && state.Settings.Navigation == NavigationStyle.Unity && !ImGui.GetIO().KeyAlt)
        {
            string speed = $"Fly speed {state.Settings.FlySpeed:0.00}   (scroll to change)";
            Vector2 text = ImGui.CalcTextSize(speed), at = new(origin.X + (size.X - text.X) / 2f, origin.Y + size.Y - text.Y - 22f);
            draw.AddRectFilled(at - new Vector2(10, 5), at + text + new Vector2(10, 5), ImGui.GetColorU32(Theme.TextBacking), Theme.WidgetRounding);
            draw.AddText(at, ImGui.GetColorU32(Theme.TextBright), speed);
        }

        Area.End();
    }

    // Alt orbits, so only a plain click picks; empty space deselects.
    private void ClickToPick(Vector2 origin, Vector2 size, bool over)
    {
        ImGuiIOPtr io = ImGui.GetIO();
        if (over && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) _pressed = !io.KeyAlt;
        if (!ImGui.IsMouseReleased(ImGuiMouseButton.Left)) return;
        bool wanted = _pressed && over && !io.KeyAlt && ImGui.GetMouseDragDelta(ImGuiMouseButton.Left, 0f).Length() < 4f;
        _pressed = false;
        if (!wanted || state.Document is not { } document) return;
        Matrix4x4 viewProjection = state.Camera.View * state.Camera.Projection(Math.Max(size.X, 1f) / Math.Max(size.Y, 1f));
        ModelDocument shown = _pose is null ? document : PosedDocument.Whole(document, _pose);
        Pick pick = ScenePicker.Pick(shown, viewProjection, size, io.MousePos - origin, state.Viewport.ShowSkeleton,
            _pose?.HiddenMaterials(state.Visibility.HiddenMaterials) ?? state.Visibility.HiddenMaterials, _pose is null ? state.Visibility.ViewHiddenShapes : _pose.HiddenShapes(state.Visibility.ViewHiddenShapes), state.Visibility.ViewHiddenBones);
        if (pick.Bone is { } bone) state.Selection.SelectBone(bone);
        else if (pick.Shape is { } shape) state.Selection.SelectShape(shape);
        else state.Selection.Clear();
    }

    private bool _pressed;
    private PosedFrame? _pose;
}
