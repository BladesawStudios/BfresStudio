using System.Diagnostics;
using BfresStudio.Rendering;
using BfresStudio.Shaded.King;
using OwlRenderingSharp;
using OwlRenderingSharp.Games.Oot.Viewing;
using OwlRenderingSharp.Graph;

namespace BfresStudio.Shaded;

/// <summary>Draws the opened Ocarina of Time model with the game's own shaders through OwlRenderingSharp.</summary>
/// <remarks>
/// While the camera moves the picture can be drawn half size with one sample (the faster preview, when the user has turned it on). A material's thumbnail is drawn without supersampling, and drawn again
/// when the material changes, or once the lighting sliders have been still for a moment.
/// </remarks>
internal sealed class OwlShadedView(StudioSettings settings, ShadedSettings look, ISharedContexts contexts) : RendererView(settings, contexts, "Owl renderer")
{
    private const long PreviewSettleMilliseconds = 350;
    private const int PreviewSize = 192;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly MaterialPictures<(string Material, PreviewShape Shape), (MaterialStamp Material, int Look)> _previews = new();
    private OwlSession? _session, _copy;
    private int _lookSeen = -1;
    private long _lookChangedAt;

    private OwlSession Session => _session ??= new OwlSession(Renderer);

    // The session of the thumbnails' thread.
    private OwlSession Copy => _copy ??= new OwlSession(Thumbnails.Renderer);

    protected override bool Available => OwlSession.Available;

    protected override bool DrawsCheaplyWhileMoving => Settings.FastShadedPreview;

    protected override int LookVersion => look.Version;

    protected override Func<CancellationToken, ModelLoads> Opening(ModelDocument document, string romfs)
    {
        // A model with edits that are not saved is prepared from the file as it would be written, so what is drawn is what the document shows.
        byte[]? edited = document.Editor is { } editor && (editor.Dirty || document.HasHeldTextures) ? editor.WritePreview(document) : null;
        string path = document.Path;
        IReadOnlyList<string> sources = Settings.RomfsPaths;
        Look lighting = OwlSession.LookOf(look);
        OwlSession session = Session, copy = Copy;
        return cancel =>
        {
            var prepared = session.Prepare(romfs, path, sources, edited, Report, cancel);
            return new ModelLoads(() => session.Load(prepared, lighting, Report, cancel), stop => copy.Load(prepared, lighting, _ => { }, stop));
        };
    }

    protected override Action<uint> Picture(OrbitCamera camera, int width, int height, bool cheap)
    {
        OwlSession session = Session;
        // Only the document's shapes are drawn, so a deleted shape is not.
        string[] hidden = HiddenNames(0), shapes = Shapes;
        Look lighting = OwlSession.LookOf(look);
        ModelPose? pose = Posed(0) is { } posed ? PoseOf(posed) : null;
        int samples = !cheap && Settings.Supersampling ? 2 : 1;
        return texture =>
        {
            session.Apply(lighting);
            session.Scene.Pose(pose);
            session.Show(hidden, shapes);
            session.Scene.RenderInto(OwlSession.CameraOf(camera), width, height, samples, texture);
        };
    }

    private static ModelPose PoseOf(NamedPose pose) => new()
    {
        Bones = pose.Bones,
        Values = [.. pose.Values.Select(v => new MaterialValue(v.Material, v.Param, v.Offset, v.Bits))],
        Textures = [.. pose.Textures.Select(t => new TextureSwap(t.Material, t.Sampler, t.Texture))],
        HiddenShapes = pose.HiddenShapes,
    };

    // The thumbnails of a whole grid ask in one frame; each is posted once and the pictures come back as they are drawn, the old one staying up until then and while the lighting sliders move.
    public override ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape)
    {
        if (!HasMaterial(model, material)) return null;
        ModelDocument shown = Shown;
        ModelData data = shown.Models[0];
        string name = data.Materials[material].Name;
        if (look.Version != _lookSeen)
        {
            _lookSeen = look.Version;
            _lookChangedAt = _clock.ElapsedMilliseconds;
        }

        // A material no shape uses (after an import that replaced the objects) has nothing to show as a mesh, so it is drawn as a sphere on any shape's vertex layout.
        if (!data.Shapes.Any(s => s.MaterialIndex == material && s.Indices.Length > 0)) shape = PreviewShape.Sphere;
        bool ready = ThumbnailReady(data.Name, name);
        var cached = _previews.Latest((name, shape));
        (MaterialStamp Material, int Look) stamp = (Thumbnails.Stamp(shown, 0, material), look.Version);
        bool settling = _clock.ElapsedMilliseconds - _lookChangedAt < PreviewSettleMilliseconds;
        if (cached is { } kept && kept.Stamp.Material == stamp.Material && (kept.Stamp.Look == stamp.Look || settling)) return kept.Frame;
        if (!ready) return cached?.Frame;
        if (data.Shapes.Count == 0)
        {
            Report("No shape uses this material.");
            return null;
        }

        if (_previews.Ask((name, shape), stamp)) PostPreview(shown, material, shape, stamp);
        return cached?.Frame;
    }

    private void PostPreview(ModelDocument shown, int material, PreviewShape shape, (MaterialStamp Material, int Look) stamp)
    {
        ModelData data = shown.Models[0];
        string name = data.Materials[material].Name;
        Camera? mesh = shape == PreviewShape.Mesh ? OwlSession.MeshCamera(data, material) : null;
        Look lighting = OwlSession.LookOf(look);
        string[] shapes = Shapes;
        ModelPose? pose = Thumbnails.Changes(shown, 0) is { } changed ? PoseOf(changed) : null;
        OwlSession session = Copy;
        Thumbnails.Renderer.Post(() =>
        {
            session.Apply(lighting);
            session.Scene.Pose(pose);
            _previews.Keep((name, shape), stamp, session.Material(name, PreviewSize, mesh, shapes));
        }, $"preview:{name}:{shape}");
    }

    protected override void ForgetPreviews() => _previews.Clear();

    protected override void Close() => _session?.Close();

    protected override void CloseThumbnails() => _copy?.Close();

    protected override CataloguePictures NewCatalogue(ISharedContexts shared) => new OwlCataloguePictures(Settings, look, shared);
}
