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

    public static bool Available => File.Exists(ModelPreparer.ExecutableUnder(AppContext.BaseDirectory));

    public static string Cache => BfShaderSharp.RenderCache.Folder("owl", 3);

    public ModelScene Scene => _scene ?? throw new InvalidOperationException("No model is open.");

    public void Open(string romfs, string modelFile, IReadOnlyList<string> romfsPaths, byte[]? edited, string? mod, Look look, Action<string> status, CancellationToken cancel = default) =>
        Load(Prepare(romfs, modelFile, romfsPaths, edited, mod, status, cancel), look, status, cancel);

    // edited, a plain BFRES, is prepared instead of the file when given. The mod's textures take the place of the game's.
    public (string Pack, string Shaders, string Name) Prepare(string romfs, string modelFile, IReadOnlyList<string> romfsPaths, byte[]? edited, string? mod, Action<string> status, CancellationToken cancel = default)
    {
        _preparer ??= new ModelPreparer(ModelPreparer.ExecutableUnder(AppContext.BaseDirectory));
        // The preparer names a model's files after its file's stem.
        using PreparationTurn turn = PreparationTurn.Wait("owl/" + KingModelSource.StemOf(modelFile), cancel);
        string? editedFile = WriteEdited(edited);
        try
        {
            return _preparer.Prepare(romfs, Cache, modelFile, string.Join('|', romfsPaths), editedFile ?? "", status, cancel, mod ?? "");
        }
        finally
        {
            DeleteQuietly(editedFile);
        }
    }

    // The open model stays if loading fails.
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

    // No named shapes means all.
    public void Show(string[] hiddenMaterials, string[] shapes) =>
        Scene.Hide(new HashSet<string>(hiddenMaterials, StringComparer.Ordinal), shapes.Length == 0 ? null : new HashSet<string>(shapes, StringComparer.Ordinal));

    // Drawn on a sphere without a mesh camera.
    public ShadedFrame Material(string material, int size, Camera? mesh, string[] shapes)
    {
        int index = Scene.MaterialIndexOf(material);
        if (index < 0) throw new InvalidOperationException($"The model has no material {material}.");
        IReadOnlySet<string>? shown = shapes.Length == 0 ? null : new HashSet<string>(shapes, StringComparer.Ordinal);
        return new ShadedFrame(size, size, Scene.RenderMaterial(mesh, size, index, mesh is null, shown));
    }

    public static Look LookOf(ShadedSettings s) =>
        new(s.SunStrength, s.KeyLight, s.SunAzimuth, s.SunElevation, s.Reflections, s.Exposure, s.Wetness, s.FogDensity, s.Occlusion, s.Subsurface);

    public static Camera CameraOf(OrbitCamera camera) => new()
    {
        Eye = camera.Eye,
        Target = camera.Target,
        Up = camera.Up,
        FovRadians = float.DegreesToRadians(camera.FovDegrees),
        NearPlane = MathF.Max(camera.NearPlane, 0.01f),
        FarPlane = camera.FarPlane,
    };

    // Null when no shape uses the material.
    public static Camera? MeshCamera(ModelData model, int material) => MaterialFraming.Of(model, material) is { } framed ? CameraOf(framed) : null;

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
        // Leftover files only take space.
        try { File.Delete(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public void Close()
    {
        _scene?.Dispose();
        _scene = null;
        _preparer?.Dispose();
        _preparer = null;
        // After two pictures the device has released every kept target.
        _device?.Targets.NextPicture();
        _device?.Targets.NextPicture();
    }
}
