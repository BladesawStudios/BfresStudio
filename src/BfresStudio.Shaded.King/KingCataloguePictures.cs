using BfresStudio.Import;
using BfresStudio.Rendering;

namespace BfresStudio.Shaded.King;

/// <summary>The Add Material window's pictures of Tears of the Kingdom and Breath of the Wild materials.</summary>
/// <remarks>The model is prepared and only the shapes of the wanted material are drawn, framed on them. A preparation given up before it finished has what it made deleted.</remarks>
internal sealed class KingCataloguePictures(StudioSettings settings, ISharedContexts contexts) : CataloguePictures(settings, contexts, "King catalogue")
{
    private KingSession? _session;
    private string? _open;

    protected override bool Available => KingSession.Available;

    protected override string? Refusal(string romfs) => GameFolders.Of(romfs) is ShadedGame.Botw or ShadedGame.Totk ? null : "No preview for this game.";

    protected override Func<CancellationToken, ShadedFrame> Job(CataloguePreviewRequest request, string romfs)
    {
        ShadedGame game = GameFolders.Of(romfs);
        IReadOnlyList<string> sources = Settings.RomfsPaths;
        KingSession session = _session ??= new KingSession(Renderer);
        return token =>
        {
            (ModelDocument document, int model, string material) = CataloguePreviewModel.Build(request, sources);
            token.ThrowIfCancellationRequested();
            Open(session, game, romfs, document, sources, token);
            return Draw(session, document, model, material);
        };
    }

    private void Open(KingSession session, ShadedGame game, string romfs, ModelDocument document, IReadOnlyList<string> sources, CancellationToken token)
    {
        byte[] plain = AsWritten(document, sources);
        string? mod = GameFolders.ModRoot(document.Path);
        string name = KingModelSource.NameOf(document.Path, plain, mod);
        bool known = KingModelSource.Prepared(game, name);
        string file = KingModelSource.Write(game, name, plain);
        token.ThrowIfCancellationRequested();
        if (_open == name) return;
        _open = null;
        try
        {
            session.Open(game, romfs, KingModelSource.Cache(game), name, file, mod, Report, token);
        }
        catch (Exception e) when (token.IsCancellationRequested && !known && e is OperationCanceledException or InvalidOperationException or IOException)
        {
            session.Close();
            KingModelSource.Discard(game, name);
            throw;
        }

        _open = name;
    }

    private static ShadedFrame Draw(KingSession session, ModelDocument document, int model, string material)
    {
        ModelData data = document.Models[model];
        var part = session.Part(data.Name, document.Models.Count == 1) ?? throw new InvalidOperationException($"{data.Name} has nothing the game's renderer draws.");
        OrbitCamera? framed = MaterialFraming.Of(data, data.Materials.ToList().FindIndex(m => m.Name == material));
        var camera = framed is null ? session.View.PreviewCamera(part) : KingSession.CameraOf(framed);
        session.View.Supersample = false;
        session.View.FieldHaze = false;
        return new ShadedFrame(Size, Size, session.View.ReadRgba8(camera, Size, Size, material, part));
    }

    protected override void Close()
    {
        _open = null;
        _session?.Close();
    }
}
