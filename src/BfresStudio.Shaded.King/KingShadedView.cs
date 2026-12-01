using BfresStudio.Import;
using BfresStudio.Rendering;
using KingRenderingSharp.Content.Animation.Posing;

namespace BfresStudio.Shaded.King;

/// <summary>Draws the opened Tears of the Kingdom or Breath of the Wild model with the game's own shaders through KingRenderingSharp.</summary>
/// <remarks>The renderer draws with the game's own lighting, so the studio's lighting sliders do not apply to it. A material's thumbnail is drawn again only when the material changes, without supersampling or haze.</remarks>
internal sealed class KingShadedView(StudioSettings settings, ISharedContexts contexts) : RendererView(settings, contexts, "King renderer")
{
    private const int PreviewSize = 192;

    private readonly MaterialPictures<(string Model, string Material), MaterialStamp> _previews = new();
    private KingSession? _session, _copy;

    private KingSession Session => _session ??= new KingSession(Renderer);

    private KingSession Copy => _copy ??= new KingSession(Thumbnails.Renderer);

    protected override bool Available => KingSession.Available;

    protected override bool Draws(int model) => true;

    protected override ShadedOptions Offers(ShadedGame game) => game switch
    {
        ShadedGame.Totk => ShadedOptions.Supersampling | ShadedOptions.FieldHaze,
        ShadedGame.Botw => ShadedOptions.Supersampling,
        _ => ShadedOptions.None,
    };

    protected override Func<CancellationToken, ModelLoads> Opening(ModelDocument document, string romfs)
    {
        ShadedGame game = GameFolders.Of(romfs);
        // Unsaved edits are prepared from the file as it would be written.
        byte[]? edited = Unsaved(document);
        string path = document.Path;
        string? mod = GameFolders.ModRoot(path);
        IReadOnlyList<string> sources = Settings.RomfsPaths;
        KingSession session = Session, copy = Copy;
        return cancel =>
        {
            byte[] plain = edited ?? ModelFiles.ReadBytes(path, sources);
            string name = KingModelSource.NameOf(path, plain, mod), file = KingModelSource.Write(game, name, plain);
            string cache = KingModelSource.Cache(game), model = session.Prepare(game, romfs, cache, name, file, mod, Report, cancel);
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
        (string Name, string[] Hidden, ModelPose? Pose)[] models =
            [.. Document!.Models.Select((model, m) => (model.Name, HiddenNames(m), Posed(m) is { } posed ? PoseOf(posed) : null))];
        bool supersampling = Settings.Supersampling, haze = Settings.FieldHaze;
        return texture =>
        {
            session.View.Supersample = supersampling;
            session.View.FieldHaze = haze;
            foreach (var (name, hidden, pose) in models)
            {
                if (session.Part(name, models.Length == 1) is not { } part) continue;
                part.Hide(hidden);
                part.Pose(pose);
            }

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

    // A grid asks in one frame; old pictures stay up until new ones arrive.
    public override ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape)
    {
        if (!HasMaterial(model, material)) return null;
        ModelDocument shown = Shown;
        string of = shown.Models[model].Name, name = shown.Models[model].Materials[material].Name;
        bool ready = ThumbnailReady(of, name);
        var cached = _previews.Latest((of, name));
        if (!ready) return cached?.Frame;
        MaterialStamp stamp = Thumbnails.Stamp(shown, model, material);
        if (cached?.Stamp == stamp || !_previews.Ask((of, name), stamp)) return cached?.Frame;
        PostPreview(shown, model, name, stamp);
        return cached?.Frame;
    }

    private void PostPreview(ModelDocument shown, int model, string material, MaterialStamp stamp)
    {
        ModelData data = shown.Models[model];
        string of = data.Name;
        bool only = shown.Models.Count == 1;
        OrbitCamera? framed = MaterialFraming.Of(data, data.Materials.ToList().FindIndex(m => m.Name == material));
        KingSession session = Copy;
        ModelPose? pose = Thumbnails.Changes(shown, model) is { } changed ? PoseOf(changed) : null;
        Thumbnails.Renderer.Post(() =>
        {
            if (session.Part(of, only) is not { } part) return;
            session.View.Supersample = false;
            session.View.FieldHaze = false;
            part.Pose(pose);
            var camera = framed is null ? session.View.PreviewCamera(part) : KingSession.CameraOf(framed);
            byte[] rgba = session.View.ReadRgba8(camera, PreviewSize, PreviewSize, material, part);
            _previews.Keep((of, material), stamp, new ShadedFrame(PreviewSize, PreviewSize, rgba));
        }, $"preview:{of}:{material}");
    }

    protected override void ForgetPreviews() => _previews.Clear();

    protected override void Close() => _session?.Close();

    protected override void CloseThumbnails() => _copy?.Close();

    protected override CataloguePictures NewCatalogue(ISharedContexts contexts) => new KingCataloguePictures(Settings, contexts);
}
