using BfresStudio.Import;
using BfresStudio.Rendering;

namespace BfresStudio.Shaded.King;

/// <summary>Draws the opened model with a game's renderer on a background thread and hands the pictures to the viewport.</summary>
/// <remarks>
/// Subclasses prepare and draw. Parameter changes are written live; other uncovered edits re-prepare while the old model stays up. <see cref="Render"/> returns the last finished picture
/// (<see cref="ViewportPictures"/>), so the UI never waits. Thumbnails use a separate <see cref="ThumbnailModel"/>.
/// </remarks>
internal abstract class RendererView : IShadedProvider, IDisposable
{
    private static readonly TimeSpan ReleaseLimit = TimeSpan.FromSeconds(20);

    private readonly ISharedContexts _contexts;
    private readonly string _name;
    private readonly ViewportPictures _pictures;
    private readonly ModelPreparations _preparations;
    private RenderThread? _thread;
    private CataloguePictures? _catalogue;
    private readonly OpenModel _model = new();
    private volatile string _status = "";
    private volatile bool _failed;
    private ShadedOptions _options;
    private readonly PictureNames _names = new();
    private readonly FailureReports _failures = new();

    protected RendererView(StudioSettings settings, ISharedContexts contexts, string name)
    {
        Settings = settings;
        _contexts = contexts;
        _name = name;
        _pictures = new ViewportPictures(contexts);
        _preparations = new ModelPreparations(job => Renderer.Post(job));
        // A failed thumbnail leaves the viewport its picture.
        Action<Exception> thumbnailFailed = e => _failures.Report(e, false);
        Thumbnails = new ThumbnailModel(() => new RenderThread(contexts, name + " thumbnails", thumbnailFailed), thumbnailFailed);
    }

    protected ThumbnailModel Thumbnails { get; }

    protected StudioSettings Settings { get; }

    protected ModelDocument? Document { get; private set; }

    // The file as it would be written, or null without unsaved edits.
    protected static byte[]? Unsaved(ModelDocument document) =>
        document.Editor is { } editor && (editor.Dirty || document.HasHeldTextures) ? editor.WritePreview(document) : null;

    // Created on first use, so an unopened game costs no context.
    protected RenderThread Renderer => _thread ??= new RenderThread(_contexts, _name, e =>
    {
        _failed = true;
        _status = $"Could not draw the model: {e.Message}";
        _failures.Report(e, true);
    });

    public string Status => _status;

    public ShadedOptions Options => _failed ? ShadedOptions.None : _options;

    public ShadedFailure? TakeFailure() => _failures.Take();

    public bool Busy => !_failed && Document is not null && (_preparations.Running && _preparations.Loaded is null || _pictures.Empty && _thread?.Pending > 0);

    public string Activity => _preparations.Loaded is not null ? "Drawing with the game's renderer"
        : _status.StartsWith("Compiling", StringComparison.Ordinal) ? "Compiling the game's shaders for your GPU" : "Preparing the model for the game's renderer";

    public float Progress => -1f;

    protected abstract bool Available { get; }

    protected virtual bool DrawsCheaplyWhileMoving => false;

    // What the pictures of a game's model take into account.
    protected abstract ShadedOptions Offers(ShadedGame game);

    protected virtual int LookVersion => 0;

    // The shapes last covered, until the open model covers the document again.
    protected string[] Shapes => _model.Shapes;

    // Reads the document now; returns work for a worker, which returns the load.
    protected abstract Func<CancellationToken, ModelLoads> Opening(ModelDocument document, string romfs);

    // Reads dependencies now; the returned job draws into a texture on the render thread.
    protected abstract Action<uint> Picture(OrbitCamera camera, int width, int height, bool cheap);

    // Runs on the render thread.
    protected abstract void Close();

    // Runs on the thumbnails' thread.
    protected abstract void CloseThumbnails();

    protected abstract void ForgetPreviews();

    protected abstract CataloguePictures NewCatalogue(ISharedContexts contexts);

    // Ignored once a model is up.
    protected void Report(string status)
    {
        if (_preparations.Loaded is null) _status = status;
    }

    protected string[] HiddenNames(int model) => _names.Hidden(Document, _model.State, model);

    // Null with neither a pose nor changed parameters.
    protected NamedPose? Posed(int model) => _names.Posed(Document, _model.State, model);

    public void Pose(PosedFrame? frame) => _names.Pose(frame);

    public void Preview(ModelDocument? shown) => _names.Preview(shown);

    public void DocumentChanged(ModelDocument? document)
    {
        Document = document;
        Reopen();
    }

    private void Reopen()
    {
        _thread?.Clear();
        _preparations.Forget();
        Thumbnails.Forget();
        _failed = false;
        _options = ShadedOptions.None;
        _pictures.Reset();
        _model.Forget();
        _status = "";
        _failures.Forget();
        _names.Pose(null);
        _names.Preview(null);
        ForgetPreviews();
    }

    // The preparers hold the cache open, so end them; the next draw restarts them.
    public void ReleaseCache()
    {
        Reopen();
        _thread?.Run(() =>
        {
            _preparations.Wait(ReleaseLimit);
            Close();
        }, ReleaseLimit);
        Thumbnails.Release(CloseThumbnails, ReleaseLimit);
        _catalogue?.Release(ReleaseLimit);
    }

    public void DocumentEdited(ModelDocument document)
    {
        Document = document;
        // A changed model gets another try.
        if (_failed) (_failed, _status) = (false, "");
        _names.Preview(null);
    }

    public void SetHiddenMaterials(IReadOnlyCollection<MaterialSelection> materials) => _names.Hide(materials);

    // Otherwise sets the status to why not.
    protected bool Ready()
    {
        if (Document is null)
        {
            _status = "Open a model to see its decompiled view.";
            return false;
        }

        // A file with no model has nothing to prepare.
        if (_failed || Document.Models.Count == 0) return false;
        Follow(Document);
        return _model.State is not null;
    }

    private void Follow(ModelDocument document)
    {
        bool running = _preparations.Running;
        if (_model.TakeUp(_preparations.Loaded))
        {
            _status = "";
            _names.Forget();
        }

        if (_model.Covers(document, out bool pardons))
        {
            if (pardons) _status = "";
        }
        else if (!running && !Thumbnails.Loading && !_model.Refused(document)) Prepare(document);
    }

    private void Prepare(ModelDocument document)
    {
        if (GameFolders.For(document, Settings.RomfsPaths) is not { } romfs)
        {
            _status = "Add the game's romfs folder in Preferences > Game to use the decompiled view.";
            return;
        }

        if (!Available)
        {
            _status = "The game renderer is not installed beside the studio.";
            return;
        }

        _options = Offers(GameFolders.Of(romfs));
        bool first = _model.State is null;
        _status = first ? "Preparing the model for the game's renderer" : "Updating the shaded view";
        // Make the thread on the window thread, before a worker posts to it.
        _ = Renderer;
        PreparedState state = PreparedState.Of(document);
        Func<CancellationToken, ModelLoads> prepare = Opening(document, romfs);
        _preparations.Start(state, cancel =>
        {
            ModelLoads loads = prepare(cancel);
            Thumbnails.Offer(state, loads.Thumbnails);
            return loads.View;
        }, e =>
        {
            Console.Error.WriteLine(e);
            _model.Refuse(document);
            _status = $"Could not {(first ? "draw the model" : "update the shaded view")}: {e.Message}";
            _failures.Report(e, first);
        });
    }

    public ShadedFrame? Render(OrbitCamera camera, int width, int height)
    {
        if (!Ready()) return null;
        width = Math.Max(width, 16);
        height = Math.Max(height, 16);
        var key = new ViewportPictures.Key(camera.View, camera.FovDegrees, width, height, _names.Version, Settings.Supersampling, Settings.FieldHaze, LookVersion);
        return _pictures.Next(Renderer, key, camera, DrawsCheaplyWhileMoving, Picture);
    }

    public abstract ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape);

    protected bool HasMaterial(int model, int material) =>
        Document is { } document && (uint)model < (uint)document.Models.Count && Draws(model) && (uint)material < (uint)document.Models[model].Materials.Count;

    protected virtual bool Draws(int model) => model == 0;

    // The previewed document, else the opened one. Needs a document.
    protected ModelDocument Shown => _names.Shown(Document)!;

    // Asking brings the thumbnails' copy up to date.
    protected bool ThumbnailReady(string model, string material)
    {
        if (!Ready()) return false;
        Thumbnails.Follow(_preparations.Running ? null : _model.State);
        return Thumbnails.Has(model, material);
    }

    public ShadedFrame? CataloguePreview(CataloguePreviewRequest request) => (_catalogue ??= NewCatalogue(_contexts)).Get(request);

    public string CatalogueNote => _catalogue?.Note ?? "";

    public void Dispose()
    {
        _preparations.Forget();
        _thread?.Dispose();
        Thumbnails.Dispose();
        _catalogue?.Dispose();
    }
}
