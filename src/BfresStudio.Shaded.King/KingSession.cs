using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Hosting.Models;
using KingRenderingSharp.Hosting.Preparers;
using KingCamera = KingRenderingSharp.Content.Rendering.Cameras.Camera;

namespace BfresStudio.Shaded.King;

/// <summary>KingRenderingSharp on one render thread: the model it has open and the preparer that makes models.</summary>
/// <remarks>
/// Used by jobs of its thread, but for <see cref="Prepare"/>, which a worker may call while no job closes the session. The preparer is a process of its own that stays up between models, and cancelling a
/// preparation ends it.
/// </remarks>
internal sealed class KingSession(RenderThread thread)
{
    private OutOfProcessPreparer? _preparer;
    private GpuApi? _gl;
    private ModelView? _view;

    // Whether the model preparer is beside the studio.
    public static bool Available => File.Exists(OutOfProcessPreparer.DefaultExecutablePath());

    public ModelView View => _view ?? throw new InvalidOperationException("No model is open.");

    // The part of the open view that draws a model of the document. The only model of a file goes by the name it was prepared under, so it is taken whatever it is called.
    public ModelPart? Part(string model, bool onlyModel) =>
        View.Parts.FirstOrDefault(p => p.Name == model) ?? (onlyModel && View.Parts.Count == 1 ? View.Parts[0] : null);

    public void Open(ShadedGame game, string romfs, string cache, string name, string file, string? mod, Action<string> status, CancellationToken cancel = default)
    {
        string model = Prepare(game, romfs, cache, name, file, mod, status, cancel);
        status("Loading the model");
        Load(game, romfs, cache, model);
    }

    private static string Target(ShadedGame game) => game == ShadedGame.Botw ? "botw" : "totk";

    // Has the preparer make the model of a file, and returns what it is called in the cache. A mod's folder, where there is one, is read before the game's.
    public string Prepare(ShadedGame game, string romfs, string cache, string name, string file, string? mod, Action<string> status, CancellationToken cancel = default)
    {
        CacheLayout layout = new(cache);
        OutOfProcessPreparer preparer = _preparer ??= new OutOfProcessPreparer(keepAlive: true);
        status("Preparing the shared assets");
        preparer.EnsureSystemAssetsAsync(romfs, layout, status, cancel, Target(game)).GetAwaiter().GetResult();
        status($"Preparing {name}");
        return preparer.PrepareAsync(new PrepareRequest(romfs, name, layout, mod is null ? null : [mod], Game: Target(game), ModelFile: file), status, cancel).GetAwaiter().GetResult();
    }

    // Loads a prepared model in place of the one open, which stays if the new one cannot be.
    public void Load(ShadedGame game, string romfs, string cache, string model)
    {
        _gl ??= GpuApi.Create(thread.Context);
        ModelView loaded = ModelView.Open(_gl, Target(game), romfs, new CacheLayout(cache), model);
        _view?.Dispose();
        _view = loaded;
    }

    public static KingCamera CameraOf(OrbitCamera camera) => new()
    {
        Eye = camera.Eye,
        Target = camera.Target,
        Up = camera.Up,
        FovDegrees = camera.FovDegrees,
        NearPlane = MathF.Max(camera.NearPlane, 0.01f),
        FarPlane = camera.FarPlane,
    };

    public void Close()
    {
        _view?.Dispose();
        _view = null;
        _preparer?.Dispose();
        _preparer = null;
    }
}
