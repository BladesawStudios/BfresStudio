using System.Collections.Concurrent;
using System.Diagnostics;
using BfresStudio.Rendering;
using BfresStudio.Shaded.King;
using OwlRenderingSharp;
using OwlRenderingSharp.Games.Oot.Viewing;
using OwlRenderingSharp.Graph;

namespace BfresStudio.Shaded;

/// <summary>Draws the opened Ocarina of Time model with the game's own shaders through OwlRenderingSharp.</summary>
/// <remarks>
/// While the camera moves the picture can be drawn half size with one sample (the faster preview, when the user has turned it on). A material's thumbnail is drawn once, without supersampling, and drawn
/// again when the lighting sliders have been still for a moment.
/// </remarks>
internal sealed class OwlShadedView(StudioSettings settings, ShadedSettings look, ISharedContexts contexts) : RendererView(settings, contexts, "Owl renderer")
{
    private const long PreviewSettleMilliseconds = 350;
    private const int PreviewSize = 192;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly ConcurrentDictionary<(string Material, PreviewShape Shape), (int Look, ShadedFrame Frame)> _previews = new();
    private readonly HashSet<(string Material, PreviewShape Shape, int Look)> _previewsAsked = [];
    private OwlSession? _session;
    private int _lookSeen = -1;
    private long _lookChangedAt;

    private OwlSession Session => _session ??= new OwlSession(Renderer);

    protected override bool Available => OwlSession.Available;

    protected override bool DrawsCheaplyWhileMoving => Settings.FastShadedPreview;

    protected override int LookVersion => look.Version;

    protected override Action Opening(ModelDocument document, string romfs)
    {
        // A model with edits that are not saved is prepared from the file as it would be written, so what is drawn is what the document shows.
        byte[]? edited = document.Editor is { Dirty: true } editor ? editor.Write() : null;
        string path = document.Path;
        IReadOnlyList<string> sources = Settings.RomfsPaths;
        Look lighting = OwlSession.LookOf(look);
        OwlSession session = Session;
        return () => session.Open(romfs, path, sources, edited, lighting, Report);
    }

    // The names of the shapes the document has now, so a deleted shape is not drawn.
    private string[] ShapeNames() => Document is { Models.Count: > 0 } document ? [.. document.Models[0].Shapes.Select(s => s.Name)] : [];

    protected override Action<uint> Picture(OrbitCamera camera, int width, int height, bool cheap)
    {
        OwlSession session = Session;
        string[] hidden = HiddenNames(), shapes = ShapeNames();
        Look lighting = OwlSession.LookOf(look);
        ModelPose? pose = Posed is { } posed ? PoseOf(posed) : null;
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

    // The thumbnails of a whole grid ask in one frame; each is posted once and the pictures come back as they are drawn. While the lighting sliders move the old picture stays up.
    public override ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape)
    {
        if (!HasMaterial(model, material)) return null;
        ModelData data = Document!.Models[0];
        string name = data.Materials[material].Name;
        if (look.Version != _lookSeen)
        {
            _lookSeen = look.Version;
            _lookChangedAt = _clock.ElapsedMilliseconds;
        }

        // A material no shape uses (after an import that replaced the objects) has nothing to show as a mesh, so it is drawn as a sphere on any shape's vertex layout.
        if (!data.Shapes.Any(s => s.MaterialIndex == material && s.Indices.Length > 0)) shape = PreviewShape.Sphere;
        _previews.TryGetValue((name, shape), out var cached);
        if (cached.Frame is not null && (cached.Look == look.Version || _clock.ElapsedMilliseconds - _lookChangedAt < PreviewSettleMilliseconds)) return cached.Frame;
        if (!Ready()) return cached.Frame;
        if (data.Shapes.Count == 0)
        {
            Report("No shape uses this material.");
            return null;
        }

        int version = look.Version;
        if (_previewsAsked.Add((name, shape, version))) PostPreview(data, material, shape, version);
        return cached.Frame;
    }

    private void PostPreview(ModelData data, int material, PreviewShape shape, int version)
    {
        string name = data.Materials[material].Name;
        Camera? mesh = shape == PreviewShape.Mesh ? OwlSession.MeshCamera(data, material) : null;
        Look lighting = OwlSession.LookOf(look);
        string[] shapes = ShapeNames();
        OwlSession session = Session;
        Renderer.Post(() =>
        {
            session.Apply(lighting);
            session.Scene.Pose(null);
            _previews[(name, shape)] = (version, session.Material(name, PreviewSize, mesh, shapes));
        }, $"preview:{name}:{shape}");
    }

    protected override void ForgetPreviews()
    {
        // The pictures kept for the grid were drawn with shapes that may be gone (or back).
        _previews.Clear();
        _previewsAsked.Clear();
    }

    protected override void Close() => _session?.Close();

    protected override CataloguePictures NewCatalogue(ISharedContexts shared) => new OwlCataloguePictures(Settings, look, shared);
}
