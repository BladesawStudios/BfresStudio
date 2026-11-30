using System.Numerics;
using BfresStudio.Shaded.King;
using OwlRenderingSharp;
using OwlRenderingSharp.Games.Oot.Viewing;
using OwlRenderingSharp.Gpu;

namespace BfresStudio.Shaded;

/// <summary>OwlRenderingSharp on one render thread: the model it has open, its device and the preparer that makes models.</summary>
/// <remarks>
/// Used by jobs of its thread, but for <see cref="Prepare"/>, which a worker may call while no job closes the session. The preparer is a process of its own that stays up between models, and cancelling a
/// preparation ends it. The prepared models and compiled shaders are kept in the user's cache folder.
/// </remarks>
internal sealed class OwlSession(RenderThread thread)
{
    private ModelPreparer? _preparer;
    private GpuDevice? _device;
    private ModelScene? _scene;
    private Look _look = Look.Default;

    // Whether the model preparer is beside the studio.
    public static bool Available => File.Exists(ModelPreparer.ExecutableUnder(AppContext.BaseDirectory));

    public static string Cache => BfShaderSharp.RenderCache.Folder("owl", 3);

    public ModelScene Scene => _scene ?? throw new InvalidOperationException("No model is open.");

    public void Open(string romfs, string modelFile, IReadOnlyList<string> romfsPaths, byte[]? edited, Look look, Action<string> status, CancellationToken cancel = default) =>
        Load(Prepare(romfs, modelFile, romfsPaths, edited, status, cancel), look, status, cancel);

    // Has the preparer make a model; a plain BFRES given as edited is prepared instead of the file, for a model with edits that are not saved.
    public (string Pack, string Shaders, string Name) Prepare(string romfs, string modelFile, IReadOnlyList<string> romfsPaths, byte[]? edited, Action<string> status, CancellationToken cancel = default)
    {
        _preparer ??= new ModelPreparer(ModelPreparer.ExecutableUnder(AppContext.BaseDirectory));
        string? editedFile = WriteEdited(edited);
        try
        {
            return _preparer.Prepare(romfs, Cache, modelFile, string.Join('|', romfsPaths), editedFile ?? "", status, cancel);
        }
        finally
        {
            DeleteQuietly(editedFile);
        }
    }

    // Loads a prepared model in place of the one open, which stays if the new one cannot be.
    public void Load((string Pack, string Shaders, string Name) prepared, Look look, Action<string> status, CancellationToken cancel = default)
    {
        status("Loading the model");
        _device ??= new GpuDevice(thread.Gl);
        _device.ProgramCacheFolder = Path.Combine(Cache, "gpu");
        CollectingDiagnostics diagnostics = new();
        ModelScene scene = new(_device, diagnostics, prepared.Pack, prepared.Shaders, prepared.Name, look);
        try
        {
            scene.Warm(status, cancel);
        }
        catch
        {
            scene.Dispose();
            throw;
        }

        foreach (RenderDiagnostic problem in diagnostics.Snapshot().Where(d => d.Severity == DiagnosticSeverity.Error)) Console.Error.WriteLine(problem);
        _scene?.Dispose();
        (_scene, _look) = (scene, look);
    }

    public void Apply(Look look)
    {
        if (look == _look) return;
        Scene.Apply(look);
        _look = look;
    }

    // Draws only the named shapes (all of the model's when none are named), without those of the hidden materials.
    public void Show(string[] hiddenMaterials, string[] shapes) =>
        Scene.Hide(new HashSet<string>(hiddenMaterials, StringComparer.Ordinal), shapes.Length == 0 ? null : new HashSet<string>(shapes, StringComparer.Ordinal));

    // One material alone: as its shapes seen from the camera given, or on a sphere when there is none.
    public ShadedFrame Material(string material, int size, Camera? mesh, string[] shapes)
    {
        int index = Scene.MaterialIndexOf(material);
        if (index < 0) throw new InvalidOperationException($"The model has no material {material}.");
        IReadOnlySet<string>? shown = shapes.Length == 0 ? null : new HashSet<string>(shapes, StringComparer.Ordinal);
        return new ShadedFrame(size, size, Scene.RenderMaterial(mesh, size, index, mesh is null, shown));
    }

    public static Look LookOf(ShadedSettings s) =>
        new(s.SunStrength, s.KeyLight, s.SunAzimuth, s.SunElevation, s.Reflections, s.Exposure, s.Wetness, s.FogDensity, s.Occlusion, s.Subsurface);

    public static Camera CameraOf(OrbitCamera camera) => CameraOf(camera.Eye, camera.Target, camera.Up, camera.FovDegrees, camera.NearPlane, camera.FarPlane);

    // A three-quarter view from the front, right and above, at the distance that fits the bounding sphere of the material's shapes, or null when none uses it.
    public static Camera? MeshCamera(ModelData model, int material)
    {
        List<ShapeData> shapes = [.. model.Shapes.Where(s => s.MaterialIndex == material && s.Indices.Length > 0)];
        if (shapes.Count == 0) return null;
        Vector3 min = shapes.Select(s => s.Min).Aggregate(Vector3.Min), max = shapes.Select(s => s.Max).Aggregate(Vector3.Max);
        Vector3 center = (min + max) / 2f;
        float radius = MathF.Max((max - min).Length() / 2f, 1e-3f), fovDegrees = 30f, distance = radius / MathF.Sin(float.DegreesToRadians(fovDegrees) / 2f) * 0.95f;
        Vector3 eye = center + Vector3.Normalize(new Vector3(0.55f, 0.4f, 1f)) * distance;
        return CameraOf(eye, center, Vector3.UnitY, fovDegrees, MathF.Max(distance * 0.1f, 0.01f), distance + radius * 3f);
    }

    private static Camera CameraOf(Vector3 eye, Vector3 target, Vector3 up, float fovDegrees, float near, float far) => new()
    {
        Eye = eye,
        Target = target,
        Up = up,
        FovRadians = float.DegreesToRadians(fovDegrees),
        NearPlane = MathF.Max(near, 0.01f),
        FarPlane = far,
    };

    private static string? WriteEdited(byte[]? edited)
    {
        if (edited is null) return null;
        Directory.CreateDirectory(Cache);
        string file = Path.Combine(Cache, "edited-" + Guid.NewGuid().ToString("N") + ".bfres");
        File.WriteAllBytes(file, edited);
        return file;
    }

    private static void DeleteQuietly(string? file)
    {
        if (file is null) return;
        // A file that cannot be removed only takes room in the cache.
        try { File.Delete(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public void Close()
    {
        _scene?.Dispose();
        _scene = null;
        _preparer?.Dispose();
        _preparer = null;
        // Two pictures on, the device has let go of every target it kept.
        _device?.Targets.NextPicture();
        _device?.Targets.NextPicture();
    }
}
