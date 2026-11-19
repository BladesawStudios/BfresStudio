using BfresStudio.Import;
using BfresStudio.Shaded.King;
using Silk.NET.OpenGL;

namespace BfresStudio.Shaded;

/// <summary>Draws the Shaded render mode with whichever game renderer reads the opened model's game: Owl for the Switch 2 game, KingRenderingSharp for Tears of the Kingdom and Breath of the Wild.</summary>
/// <remarks>
/// The game is told from the romfs folder the file sits in, else the first game folder in Preferences. Every call goes to the renderer chosen when the document last changed, and both stay
/// created, so switching between games' files is only a change of who is asked. A file in no game's folder goes to Owl, whose status says the romfs is missing.
/// </remarks>
public sealed class GameShadedView : IShadedProvider, IDisposable
{
    private readonly StudioSettings _settings;
    private readonly ShadedView _owl;
    private readonly KingShadedView _king;
    private IShadedProvider _active;

    public GameShadedView(GL gl, StudioSettings settings, ShadedSettings look)
    {
        _settings = settings;
        _owl = new ShadedView(gl, settings, look);
        _king = new KingShadedView(settings);
        _active = _owl;
    }

    public string Status => _active.Status;

    public bool Busy => _active.Busy;

    public string Activity => _active.Activity;

    public float Progress => _active.Progress;

    public void DocumentChanged(ModelDocument? document)
    {
        ShadedGame game = GameOf(document);
        IShadedProvider chosen = game is ShadedGame.Totk or ShadedGame.Botw ? _king : _owl;
        // The renderer left is told there is no model, so it lets go of what it prepared.
        if (!ReferenceEquals(chosen, _active)) _active.DocumentChanged(null);
        _active = chosen;
        _active.DocumentChanged(document);
    }

    private ShadedGame GameOf(ModelDocument? document)
    {
        if (document is null) return ShadedGame.Unknown;
        string? romfs = GameFolders.Find(document.Path) ?? _settings.RomfsPaths.FirstOrDefault(GameFolders.Is);
        return romfs is null ? ShadedGame.Unknown : GameFolders.Of(romfs);
    }

    public void ReleaseCache()
    {
        _owl.ReleaseCache();
        _king.ReleaseCache();
    }

    public ShadedFrame? Render(OrbitCamera camera, int width, int height) => _active.Render(camera, width, height);

    public void DocumentEdited(ModelDocument document) => _active.DocumentEdited(document);

    public void SetHiddenMaterials(IReadOnlyCollection<int> materials) => _active.SetHiddenMaterials(materials);

    public ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape) => _active.MaterialPreview(model, material, shape);

    public ShadedFrame? CataloguePreview(string modelPath, string material) => _king.CataloguePreview(modelPath, material);

    public string CatalogueNote => _king.CatalogueNote;

    public void Dispose()
    {
        _owl.Dispose();
        _king.Dispose();
    }
}
