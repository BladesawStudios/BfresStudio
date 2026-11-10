using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The area at the right that edits the viewport: what it draws and how its camera looks, as panels of labelled rows.</summary>
/// <remarks>It writes straight into the camera and the viewport settings of the state, so a change shows on the next frame. Distances are shown in the model's units.</remarks>
public sealed class PropertiesPanel(StudioState state)
{
    public void Draw(Rect rect)
    {
        Area.Begin("Properties", rect, Theme.Area);
        Area.BeginHeader();
        ImGui.PushFont(Fonts.Strong);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Properties");
        ImGui.PopFont();
        Area.EndHeader();

        Area.BeginBody("properties body");
        Display();
        Camera();
        Area.EndBody();
        Area.End();
    }

    private void Display()
    {
        using Section section = Section.Begin("Viewport Display");
        if (!section.Open) return;
        bool grid = state.Viewport.ShowGrid, axes = state.Viewport.ShowAxes;
        if (Props.Check("Grid", ref grid)) state.Viewport.ShowGrid = grid;
        if (Props.Check("Axes", ref axes)) state.Viewport.ShowAxes = axes;
    }

    private void Camera()
    {
        OrbitCamera camera = state.Camera;
        using Section section = Section.Begin("Camera");
        if (!section.Open) return;
        int lens = camera.Orthographic ? 1 : 0;
        if (Props.Segmented("Lens", ref lens, ["Perspective", "Orthographic"])) camera.Orthographic = lens == 1;
        float fov = camera.FovDegrees, near = camera.NearPlane, far = camera.FarPlane, distance = camera.Distance;
        if (Props.Slider("Field of View", ref fov, 10f, 120f, "%.0f°")) camera.FovDegrees = fov;
        if (Props.Drag("Distance", ref distance, 0.05f, OrbitCamera.MinDistance, 100000f)) camera.Distance = distance;
        if (Props.Drag("Clip Start", ref near, 0.01f, 0.001f, 100f)) camera.NearPlane = near;
        if (Props.Drag("Clip End", ref far, 1f, 10f, 100000f, "%.0f")) camera.FarPlane = far;
        Vector3 target = camera.Target;
        Props.Value("Target", $"{target.X:0.00}  {target.Y:0.00}  {target.Z:0.00}");
    }
}
