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
        Selection();
        Display();
        if (Offered.HasFlag(ShadedOptions.Lighting)) Lighting();
        Performance();
        Camera();
        if (EmptySpace.Clicked(float.MinValue, ImGui.GetCursorScreenPos().Y)) state.Selection.Clear();
    }

    // What the game's renderer takes into account, in the mode that uses it.
    private ShadedOptions Offered => state.Viewport.Mode == RenderMode.Shaded ? state.Shaded?.Options ?? ShadedOptions.None : ShadedOptions.None;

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
        TextureGame? detected = GameProfiles.Detect(document);
        Props.Value("Game", state.Game is { } game ? $"{GameProfiles.Name(game)}{(state.Settings.GameOverride is null ? " (detected)" : " (set)")}" : "unknown");
        int choice = state.Settings.GameOverride is { } set ? (int)set + 1 : 0;
        if (Props.Segmented("Game Profile", ref choice, ["Auto", "TotK", "OOT", "BotW"])) state.Settings.GameOverride = choice == 0 ? null : (TextureGame)(choice - 1);
        if (detected is null && state.Settings.GameOverride is null) Note.Draw("Pick a game so new textures follow its habits.");
        Props.Value("Models", document.Models.Count.ToString());
        Props.Value("Shapes", document.ShapeCount.ToString());
        Props.Value("Triangles", document.TriangleCount.ToString("N0"));
        Props.Value("Materials", document.MaterialCount.ToString());
        Props.Value("Textures", document.Textures.Count.ToString());
        (Vector3 min, Vector3 max) = document.Bounds;
        Vector3 size = max - min;
        Props.Value("Size", $"{size.X:0.##}  {size.Y:0.##}  {size.Z:0.##}");
    }

    private void Selection()
    {
        if (state.Document is not { } document) return;
        if (state.Selection.Bone is { } picked)
        {
            ModelData model = document.Models[picked.Model];
            BoneData bone = model.Skeleton[picked.Bone];
            using Section section = Section.Begin("Bone");
            if (!section.Open) return;
            if (Props.Editable("Name", $"bone{picked.Model}.{picked.Bone}", bone.Name) is { } boneName) state.Edit(new RenameBone(picked.Model, picked.Bone, boneName));
            Props.Clipped("Parent", bone.Parent >= 0 && bone.Parent < model.Skeleton.Count ? model.Skeleton[bone.Parent].Name : "none");
            Props.Value("Position", Triple(bone.Position, "0.###"));
            Props.Value("Rotation", Triple(bone.RotationDegrees, "0.#"));
            Props.Value("Scale", Triple(bone.Scale, "0.###"));
            Props.Value("Head", Triple(bone.Head, "0.###"));
            // The file's visible bit; the outliner's eye only hides in the view.
            bool visible = bone.Visible;
            if (Props.Check("Visible", ref visible)) state.Edit(new SetBoneVisible(picked.Model, picked.Bone, visible));
            bool inView = !state.Visibility.ViewHiddenBones.Contains(picked);
            if (Props.Check("Show In View", ref inView)) state.Visibility.SetBonesHidden([picked], !inView);
        }
        else if (state.Selection.Shape is { } s)
        {
            ModelData model = document.Models[s.Model];
            ShapeData shape = model.Shapes[s.Shape];
            using Section section = Section.Begin("Object");
            if (!section.Open) return;
            if (Props.Editable("Name", $"shape{s.Model}.{s.Shape}", shape.Name) is { } shapeName) state.Edit(new RenameShape(s.Model, s.Shape, shapeName));
            Props.Clipped("Material", shape.MaterialIndex >= 0 && shape.MaterialIndex < model.Materials.Count ? model.Materials[shape.MaterialIndex].Name : "none");
            Props.Value("Triangles", (shape.Indices.Length / 3).ToString("N0"));
            Props.Value("Vertices", shape.VertexCount.ToString("N0"));
            Props.Value("Detail Levels", (1 + (shape.Levels?.Count ?? 0)).ToString());
            Props.Value("Size", Triple(shape.Max - shape.Min, "0.##"));
            // Shapes have no visible bit, so this sets the material's, affecting every shape using it.
            if (shape.MaterialIndex >= 0 && shape.MaterialIndex < model.Materials.Count)
            {
                bool visible = model.Materials[shape.MaterialIndex].Visible;
                if (Props.Check("Visible", ref visible)) state.Visibility.SetMaterialHidden(s.Model, shape.MaterialIndex, !visible);
            }

            bool inView = !state.Visibility.ViewHiddenShapes.Contains(s);
            if (Props.Check("Show In View", ref inView)) state.Visibility.SetShapesHidden([s], !inView);
        }
    }

    private static string Triple(Vector3 v, string format) => $"{v.X.ToString(format)}  {v.Y.ToString(format)}  {v.Z.ToString(format)}";

    private void Display()
    {
        using Section section = Section.Begin("Viewport Display");
        if (!section.Open) return;
        RenderMode mode = state.Viewport.Mode;
        if (Props.RenderModeRow("Render Mode", ref mode)) state.Viewport.Mode = mode;
        bool grid = state.Viewport.ShowGrid, axes = state.Viewport.ShowAxes;
        if (Props.Check("Grid", ref grid)) state.Viewport.ShowGrid = grid;
        if (Props.Check("Axes", ref axes)) state.Viewport.ShowAxes = axes;
        bool skeleton = state.Viewport.ShowSkeleton;
        if (Props.Check("Skeleton", ref skeleton)) state.Viewport.ShowSkeleton = skeleton;
        if (!Offered.HasFlag(ShadedOptions.FieldHaze)) return;
        bool haze = state.Settings.FieldHaze;
        if (Props.Check("Field Haze", ref haze)) state.Settings.FieldHaze = haze;
    }

    private void Performance()
    {
        ShadedOptions offered = Offered;
        if ((offered & (ShadedOptions.Supersampling | ShadedOptions.FastPreview)) == 0) return;
        using Section section = Section.Begin("Performance");
        if (!section.Open) return;
        bool supersampling = state.Settings.Supersampling;
        if (offered.HasFlag(ShadedOptions.Supersampling) && Props.Check("Supersampling", ref supersampling)) state.Settings.Supersampling = supersampling;
        if (!offered.HasFlag(ShadedOptions.FastPreview)) return;
        bool fast = state.Settings.FastShadedPreview;
        if (Props.Check("Fast Preview", ref fast)) state.Settings.FastShadedPreview = fast;
        if (ImGui.IsItemHovered()) Tooltip.Show("While the view moves.");
    }

    private void Lighting()
    {
        ShadedSettings look = state.ShadedLook;
        using Section section = Section.Begin("Decompiled Lighting");
        if (!section.Open) return;
        float azimuth = look.SunAzimuth, elevation = look.SunElevation, reflections = look.Reflections;
        float sun = look.SunStrength, key = look.KeyLight, exposure = look.Exposure, wet = look.Wetness, fog = look.FogDensity, occlusion = look.Occlusion, skin = look.Subsurface;
        if (Props.Slider("Sun Strength", ref sun, 0f, 8f, "%.2f")) look.SunStrength = sun;
        if (Props.Slider("Sun Angle", ref azimuth, -180f, 180f, "%.0f deg")) look.SunAzimuth = azimuth;
        if (Props.Slider("Sun Height", ref elevation, 0f, 90f, "%.0f deg")) look.SunElevation = elevation;
        if (Props.Slider("Key Light", ref key, 0f, 20f, "%.1f")) look.KeyLight = key;
        if (Props.Slider("Exposure", ref exposure, 0.02f, 1f, "%.2f")) look.Exposure = exposure;
        if (Props.Slider("Reflections", ref reflections, 0f, 2f, "%.2f")) look.Reflections = reflections;
        if (Props.Slider("Wetness", ref wet, 0f, 1f, "%.2f")) look.Wetness = wet;
        if (Props.Slider("Fog Density", ref fog, 0f, 4f, "%.2f")) look.FogDensity = fog;
        if (Props.Slider("Occlusion", ref occlusion, 0f, 2f, "%.2f")) look.Occlusion = occlusion;
        if (Props.Slider("Skin Scatter", ref skin, 0f, 1f, "%.2f")) look.Subsurface = skin;
        ImGui.Dummy(new Vector2(0, 4));
        ImGui.SetCursorPosX(MathF.Min(Theme.LabelWidth, MathF.Max(0f, ImGui.GetContentRegionAvail().X - 90f - 8f)) + ImGui.GetCursorStartPos().X);
        if (ImGui.Button("Reset", new Vector2(90, 0))) look.Reset();
    }

    private void Camera()
    {
        OrbitCamera camera = state.Camera;
        using Section section = Section.Begin("Camera");
        if (!section.Open) return;
        int lens = camera.Orthographic ? 1 : 0;
        if (Props.Segmented("Lens", ref lens, ["Persp", "Ortho"])) camera.Orthographic = lens == 1;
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
