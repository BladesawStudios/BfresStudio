using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The two pictures of the import window, with one camera: the model the import is for as it is, and as it would be after the import.</summary>
/// <remarks>
/// Each shape is drawn in the colour of its material, with the model's own textures, or as clay. Dragging either picture turns both. The two models are framed together to fill the pictures, so a difference in size or
/// place shows, and are fitted again as the pictures change shape, keeping the user's own zoom.
/// </remarks>
internal sealed class ModelImportPreview(ViewportRenderer renderer) : IDisposable
{
    private static readonly string[] Looks = ["Material colours", "Textured", "Clay"];
    private const int Colored = 0, Textured = 1;

    private readonly OrbitCamera _camera = new();
    private PreviewPanel? _before, _after;
    private (int Readings, bool Replace, bool Remove, bool Textured, string Meshes)? _shown;
    private (int Readings, bool Replace, bool Remove)? _framed;
    private (ModelDocument Document, int Model, bool Textured)? _beforeShown;
    private int _look;
    private bool _bones = true;
    // Aspect 0 means not yet framed.
    private Vector3[] _points = [];
    private Vector3 _center;
    private float _aspect;
    private float _height;

    public void Dispose()
    {
        _before?.Dispose();
        _after?.Dispose();
    }

    public void Forget() => (_shown, _framed, _beforeShown) = (null, null, null);

    // below is reserved for what follows.
    public void Draw(ModelDocument document, ModelImportChoices choices, float below)
    {
        float around = ImGui.GetTextLineHeightWithSpacing() + ImGui.GetFrameHeightWithSpacing() + ImGui.GetStyle().ItemSpacing.Y * 2f;
        _height = MathF.Max(Theme.PreviewHeight, MathF.Floor(ImGui.GetContentRegionAvail().Y - around - below));
        _before ??= renderer.NewPreviewPanel();
        _after ??= renderer.NewPreviewPanel();
        Load(document, choices);
        float width = MathF.Floor((ImGui.GetContentRegionAvail().X - Theme.PreviewSpacing) / 2f);
        Fit(width / _height);
        View("Current model", _before, width);
        ImGui.SameLine(0f, Theme.PreviewSpacing);
        Vector2 at = View("After import", _after, width);
        ImportedModel imported = choices.Imported!;
        string text = $"{choices.Meshes.Length} of {Words.Count(imported.Meshes.Count, "mesh", "meshes")}, {Words.Count(choices.Meshes.Sum(i => imported.Meshes[i].Indices.Length / 3), "triangle")}";
        ImGui.GetWindowDrawList().AddText(at + new Vector2(Theme.PreviewSpacing, _height - Theme.RowHeight), ImGui.GetColorU32(Theme.TextBright), text);
        ImGui.SetNextItemWidth(Flow.Fit(Theme.ShortFieldWidth));
        ImGui.Combo("##look", ref _look, Looks, Looks.Length);
        ImGui.SameLine();
        ImGui.Checkbox("Bones", ref _bones);
        ImGui.SameLine();
        if (ImGui.Button("Reset view")) Forget();
    }

    private void Load(ModelDocument document, ModelImportChoices choices)
    {
        bool textured = _look == Textured;
        var now = (choices.Readings, choices.Replace, choices.RemoveObjects, textured, $"{string.Join(',', choices.Meshes)}|{string.Join(',', choices.Materials)}");
        if (_shown == now) return;
        _shown = now;
        ModelDocument before = document with { Models = [document.Models[choices.Model]] };
        ModelDocument after = ModelImport.Preview(document, choices.Model, choices.Imported!, choices.Meshes, choices.Materials, choices.Replace, textured, choices.RemoveObjects, choices.Targets is { } targets ? targets.Shapes.ToHashSet() : null);
        _after!.Load(after);
        if (_beforeShown is not { } was || !ReferenceEquals(was.Document, document) || was.Model != choices.Model || was.Textured != textured)
        {
            _before!.Load(textured ? before : before with { Images = null });
            _beforeShown = (document, choices.Model, textured);
        }

        // The camera moves only when the model changes shape.
        if (_framed == (choices.Readings, choices.Replace, choices.RemoveObjects)) return;
        _framed = (choices.Readings, choices.Replace, choices.RemoveObjects);
        (_points, _aspect) = ([.. ModelImport.Points(before), .. ModelImport.Points(after)], 0f);
    }

    // Keeps the user's zoom.
    private void Fit(float aspect)
    {
        if (_points.Length == 0 || aspect == _aspect) return;
        if (_aspect > 0f) _camera.Distance *= _camera.DistanceToFit(_center, _points, aspect) / _camera.DistanceToFit(_center, _points, _aspect);
        else Frame(aspect);
        _aspect = aspect;
    }

    private void Frame(float aspect)
    {
        Vector3 min = _points.Aggregate(Vector3.Min), max = _points.Aggregate(Vector3.Max);
        _center = (min + max) / 2f;
        _camera.Target = _center;
        _camera.Distance = _camera.DistanceToFit(_center, _points, aspect);
        _camera.NearPlane = MathF.Max(_camera.Distance * 0.01f, 0.001f);
        _camera.FarPlane = _camera.Distance * 50f + 100f;
    }

    // Returns where the picture starts.
    private Vector2 View(string title, PreviewPanel panel, float width)
    {
        ImGui.BeginGroup();
        ImGui.TextUnformatted(title);
        Func<int, Vector3?>? tint = _look == Colored ? material => Theme.Distinct(material) : null;
        uint texture = panel.Render(_camera, _look == Textured ? RenderMode.Textured : RenderMode.Clay, _bones, tint, (int)width, (int)_height);
        Vector2 at = ImGui.GetCursorScreenPos(), size = new(width, _height);
        ImGui.InvisibleButton("##" + title, size, ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonMiddle | ImGuiButtonFlags.MouseButtonRight);
        ImGui.GetWindowDrawList().AddImage((IntPtr)texture, at, at + size, new Vector2(0, 1), new Vector2(1, 0));
        bool hovered = ImGui.IsItemHovered(), active = ImGui.IsItemActive();
        ImGuiIOPtr io = ImGui.GetIO();
        if (active && ImGui.IsMouseDragging(ImGuiMouseButton.Left)) _camera.Orbit(-io.MouseDelta.X * 0.01f, io.MouseDelta.Y * 0.01f);
        if (active && (ImGui.IsMouseDragging(ImGuiMouseButton.Middle) || ImGui.IsMouseDragging(ImGuiMouseButton.Right))) _camera.Pan(io.MouseDelta.X, io.MouseDelta.Y, _height);
        if (hovered && io.MouseWheel != 0f) _camera.Zoom(io.MouseWheel);
        ImGui.EndGroup();
        return at;
    }
}
