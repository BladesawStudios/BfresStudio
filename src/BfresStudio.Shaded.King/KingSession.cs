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

    public static bool Available => File.Exists(OutOfProcessPreparer.DefaultExecutablePath());

    public ModelView View => _view ?? throw new InvalidOperationException("No model is open.");

    // A file's only model goes by its prepared name.
    public ModelPart? Part(string model, bool onlyModel) =>
        View.Parts.FirstOrDefault(p => p.Name == model) ?? (onlyModel && View.Parts.Count == 1 ? View.Parts[0] : null);

    // For a passing picture, whose preparation is not kept once given up.
    public void Open(ShadedGame game, string romfs, string name, byte[] plain, string? mod, Action<string> status, CancellationToken cancel)
    {
        string model = Prepare(game, romfs, name, plain, mod, status, cancel, disposable: true);
        status("Loading the model");
        Load(game, romfs, model);
    }

    private static string Target(ShadedGame game) => game == ShadedGame.Botw ? "botw" : "totk";

    // Returns the name Load takes, reading the mod folder before the game's. A disposable preparation cancelled part way leaves no files.
    public string Prepare(ShadedGame game, string romfs, string name, byte[] plain, string? mod, Action<string> status, CancellationToken cancel = default, bool disposable = false)
    {
        string cache = KingModelSource.Cache(game);
        using PreparationTurn turn = PreparationTurn.Wait(Path.Combine(cache, name), cancel);
        bool fresh = !KingModelSource.Prepared(game, name);
        try
        {
            string file = KingModelSource.Write(game, name, plain);
            cancel.ThrowIfCancellationRequested();
            CacheLayout layout = new(cache);
            OutOfProcessPreparer preparer = _preparer ??= new OutOfProcessPreparer(keepAlive: true);
            status("Preparing the shared assets");
            preparer.EnsureSystemAssetsAsync(romfs, layout, status, cancel, Target(game)).GetAwaiter().GetResult();
            status($"Preparing {name}");
            return preparer.PrepareAsync(new PrepareRequest(romfs, name, layout, mod is null ? null : [mod], Game: Target(game), ModelFile: file), status, cancel).GetAwaiter().GetResult();
        }
        catch (Exception e) when (disposable && fresh && cancel.IsCancellationRequested && e is OperationCanceledException or InvalidOperationException or IOException)
        {
            KingModelSource.Discard(game, name);
            throw;
        }
    }

    // The open model stays if loading fails.
    public void Load(ShadedGame game, string romfs, string model)
    {
        _gl ??= GpuApi.Create(thread.Context);
        ModelView loaded = ModelView.Open(_gl, Target(game), romfs, new CacheLayout(KingModelSource.Cache(game)), model);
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
