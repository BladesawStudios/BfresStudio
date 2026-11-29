using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Hosting.Models;
using KingRenderingSharp.Hosting.Preparers;
using KingCamera = KingRenderingSharp.Content.Rendering.Cameras.Camera;

namespace BfresStudio.Shaded.King;

/// <summary>KingRenderingSharp on one render thread: the model it has open and the preparer that makes models.</summary>
/// <remarks>Used only by jobs of its thread. The preparer is a process of its own that stays up between models, and cancelling an opening ends it.</remarks>
internal sealed class KingSession(RenderThread thread)
{
    private OutOfProcessPreparer? _preparer;
    private GpuApi? _gl;
    private ModelView? _view;

    // Whether the model preparer is beside the studio.
    public static bool Available => File.Exists(OutOfProcessPreparer.DefaultExecutablePath());

    public ModelView View => _view ?? throw new InvalidOperationException("No model is open.");

    public void Open(ShadedGame game, string romfs, string cache, string name, string file, Action<string> status, CancellationToken cancel = default)
    {
        string target = game == ShadedGame.Botw ? "botw" : "totk";
        CacheLayout layout = new(cache);
        OutOfProcessPreparer preparer = _preparer ??= new OutOfProcessPreparer(keepAlive: true);
        status("Preparing the shared assets");
        preparer.EnsureSystemAssetsAsync(romfs, layout, status, cancel, target).GetAwaiter().GetResult();
        status($"Preparing {name}");
        string model = preparer.PrepareAsync(new PrepareRequest(romfs, name, layout, Game: target, ModelFile: file), status, cancel).GetAwaiter().GetResult();

        status("Loading the model");
        _view?.Dispose();
        _view = null;
        _gl ??= GpuApi.Create(thread.Context);
        _view = ModelView.Open(_gl, target, romfs, layout, model);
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
