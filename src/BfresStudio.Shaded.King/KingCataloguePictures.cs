using System.Numerics;
using System.Security.Cryptography;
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
        byte[] plain = document.Editor is { Dirty: true } editor ? editor.Write() : ModelFiles.ReadBytes(document.Path, sources);
        bool known = KingModelSource.Prepared(game, $"{KingModelSource.StemOf(document.Path)}-{Convert.ToHexString(SHA256.HashData(plain))[..12]}");
        (string name, string file) = KingModelSource.Write(game, document.Path, plain);
        token.ThrowIfCancellationRequested();
        if (_open == name) return;
        _open = null;
        try
        {
            session.Open(game, romfs, KingModelSource.Cache(game), name, file, Report, token);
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
        int index = data.Materials.ToList().FindIndex(m => m.Name == material);
        List<ShapeData> shapes = index >= 0 ? [.. data.Shapes.Where(s => s.MaterialIndex == index && s.Indices.Length > 0)] : [];
        (Vector3 min, Vector3 max) = shapes.Count > 0
            ? (shapes.Select(s => s.Min).Aggregate(Vector3.Min), shapes.Select(s => s.Max).Aggregate(Vector3.Max))
            : part.Bounds;
        OrbitCamera camera = new();
        float radius = MathF.Max(Vector3.Distance(min, max) / 2f, 1e-3f);
        camera.Frame((min + max) / 2f, radius);
        camera.Distance *= 0.85f;
        camera.NearPlane = MathF.Max(camera.Distance * 0.05f, 0.01f);
        camera.FarPlane = MathF.Max(camera.Distance + radius * 3f, 100f);
        session.View.Supersample = false;
        session.View.FieldHaze = false;
        return new ShadedFrame(Size, Size, session.View.ReadRgba8(KingSession.CameraOf(camera), Size, Size, material, part));
    }

    protected override void Close()
    {
        _open = null;
        _session?.Close();
    }
}
