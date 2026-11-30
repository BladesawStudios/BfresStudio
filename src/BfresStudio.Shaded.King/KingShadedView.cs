using BfresStudio.Import;
using BfresStudio.Rendering;
using KingRenderingSharp.Content.Animation.Posing;

namespace BfresStudio.Shaded.King;

/// <summary>Draws the opened Tears of the Kingdom or Breath of the Wild model with the game's own shaders through KingRenderingSharp.</summary>
/// <remarks>The renderer draws with the game's own lighting, so the studio's lighting sliders do not apply to it. A material's thumbnail is drawn again only when the material changes, without supersampling or haze.</remarks>
internal sealed class KingShadedView(StudioSettings settings, ISharedContexts contexts) : RendererView(settings, contexts, "King renderer")
{
    private const int PreviewSize = 192;

    private readonly MaterialPictures<string, MaterialStamp> _previews = new();
    private KingSession? _session, _copy;

    private KingSession Session => _session ??= new KingSession(Renderer);

    // The session of the thumbnails' thread.
    private KingSession Copy => _copy ??= new KingSession(Thumbnails.Renderer);

    protected override bool Available => KingSession.Available;

    protected override Func<CancellationToken, ModelLoads> Opening(ModelDocument document, string romfs)
    {
        ShadedGame game = GameFolders.Of(romfs);
        // A model with edits that are not saved is prepared from the file as it would be written, so what is drawn is what the document shows.
        byte[]? edited = document.Editor is { Dirty: true } editor ? editor.Write() : null;
        string path = document.Path;
        IReadOnlyList<string> sources = Settings.RomfsPaths;
        KingSession session = Session, copy = Copy;
        return cancel =>
        {
            (string name, string file) = KingModelSource.Write(game, path, edited ?? ModelFiles.ReadBytes(path, sources));
            string cache = KingModelSource.Cache(game), model = session.Prepare(game, romfs, cache, name, file, Report, cancel);
            return new ModelLoads(() =>
            {
                Report("Loading the model");
                session.Load(game, romfs, cache, model);
            }, _ => copy.Load(game, romfs, cache, model));
        };
    }

    protected override Action<uint> Picture(OrbitCamera camera, int width, int height, bool cheap)
    {
        KingSession session = Session;
        string[] hidden = HiddenNames();
        ModelPose? pose = Posed is { } posed ? PoseOf(posed) : null;
        bool supersampling = Settings.Supersampling, haze = Settings.FieldHaze;
        return texture =>
        {
            session.View.Supersample = supersampling;
            session.View.FieldHaze = haze;
            session.View.Hide(hidden);
            session.View.Pose(pose);
            session.View.Draw(KingSession.CameraOf(camera), width, height, texture);
        };
    }

    private static ModelPose PoseOf(NamedPose pose) => new()
    {
        Bones = pose.Bones,
        Values = [.. pose.Values.Select(v => new MaterialValue(v.Material, v.Param, v.Offset, v.Bits))],
        Textures = [.. pose.Textures.Select(t => new TextureSwap(t.Material, t.Sampler, t.Texture))],
        HiddenShapes = pose.HiddenShapes,
    };

    // The thumbnails of a whole grid ask in one frame; each is posted once and the pictures come back as they are drawn, the old one staying up until then.
    public override ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape)
    {
        if (!HasMaterial(model, material)) return null;
        ModelDocument shown = Shown;
        string name = shown.Models[0].Materials[material].Name;
        bool ready = ThumbnailReady(name);
        var cached = _previews.Latest(name);
        if (!ready) return cached?.Frame;
        MaterialStamp stamp = Thumbnails.Stamp(shown, material);
        if (cached?.Stamp == stamp || !_previews.Ask(name, stamp)) return cached?.Frame;
        KingSession session = Copy;
        ModelPose? pose = Thumbnails.Changes(shown) is { } changed ? PoseOf(changed) : null;
        Thumbnails.Renderer.Post(() =>
        {
            session.View.Supersample = false;
            session.View.FieldHaze = false;
            session.View.Pose(pose);
            byte[] rgba = session.View.ReadRgba8(session.View.PreviewCamera(), PreviewSize, PreviewSize, name);
            _previews.Keep(name, stamp, new ShadedFrame(PreviewSize, PreviewSize, rgba));
        }, "preview:" + name);
        return cached?.Frame;
    }

    protected override void ForgetPreviews() => _previews.Clear();

    protected override void Close() => _session?.Close();

    protected override void CloseThumbnails() => _copy?.Close();

    protected override CataloguePictures NewCatalogue(ISharedContexts contexts) => new KingCataloguePictures(Settings, contexts);
}
