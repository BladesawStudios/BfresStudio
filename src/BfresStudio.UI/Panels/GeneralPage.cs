using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The General tab: what is open, then how the viewport draws it and how its camera looks.</summary>
/// <remarks>The camera and viewport sections write straight into the state, so a change shows on the next frame. Distances are in the model's units.</remarks>
public sealed class GeneralPage(StudioState state)
{
    public void Draw()
    {
        File();
        Display();
        Camera();
    }

    private void File()
    {
        using Section section = Section.Begin("File");
        if (!section.Open) return;
        if (state.Document is not { } document)
        {
            Dim("Nothing is open.");
            return;
        }

        Props.Clipped("Name", document.Name);
        Props.Clipped("Path", document.Path);
        Props.Value("Platform", document.Platform);
        Props.Value("Version", document.Version);
        Props.Value("Models", document.Models.Count.ToString());
        Props.Value("Shapes", document.ShapeCount.ToString());
        Props.Value("Triangles", document.TriangleCount.ToString("N0"));
        Props.Value("Materials", document.MaterialCount.ToString());
        Props.Value("Textures", document.Textures.Count.ToString());
        (Vector3 min, Vector3 max) = document.Bounds;
        Vector3 size = max - min;
        Props.Value("Size", $"{size.X:0.##}  {size.Y:0.##}  {size.Z:0.##}");
    }

    private void Display()
    {
        using Section section = Section.Begin("Viewport Display");
        if (!section.Open) return;
        int mode = (int)state.Viewport.Mode;
        if (Props.Segmented("Render Mode", ref mode, ["Wire", "Clay", "Textured", "Shaded"])) state.Viewport.Mode = (RenderMode)mode;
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

    internal static void Dim(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor();
    }
}
