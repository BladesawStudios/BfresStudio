using BfresStudio.Import;
using BfresStudio.Rendering;

namespace BfresStudio.Shaded.King;

/// <summary>Draws the opened model with a game's renderer on a background thread and hands the pictures to the viewport.</summary>
/// <remarks>
/// A subclass says how its renderer prepares a model and draws it. The model is prepared from the file as it is then. A parameter changed since is written into the open model, and an edit the
/// preparation does not cover has the model prepared again while the open one stays on screen. <see cref="Render"/> returns the last picture finished (<see cref="ViewportPictures"/>), so the
/// interface never waits. Material thumbnails are drawn apart from the viewport, from a copy of the model (<see cref="ThumbnailModel"/>).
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
    private readonly PictureNames _names = new();
    private readonly FailureReports _failures = new();

    protected RendererView(StudioSettings settings, ISharedContexts contexts, string name)
    {
        Settings = settings;
        _contexts = contexts;
        _name = name;
        _pictures = new ViewportPictures(contexts);
        _preparations = new ModelPreparations(job => Renderer.Post(job));
        // A thumbnail that fails leaves the viewport its picture.
        Action<Exception> thumbnailFailed = e => _failures.Report(e, false);
        Thumbnails = new ThumbnailModel(() => new RenderThread(contexts, name + " thumbnails", thumbnailFailed), thumbnailFailed);
    }

    protected ThumbnailModel Thumbnails { get; }

    protected StudioSettings Settings { get; }

    protected ModelDocument? Document { get; private set; }

    // Created on first use, so a game that is never opened costs no context.
    protected RenderThread Renderer => _thread ??= new RenderThread(_contexts, _name, e =>
    {
        _failed = true;
        _status = $"Could not draw the model: {e.Message}";
        _failures.Report(e, true);
    });

    public string Status => _status;

    public ShadedFailure? TakeFailure() => _failures.Take();

    public bool Busy => !_failed && Document is not null && (_preparations.Running && _preparations.Loaded is null || _pictures.Empty && _thread?.Pending > 0);

    public string Activity => _preparations.Loaded is not null ? "Drawing with the game's renderer"
        : _status.StartsWith("Compiling", StringComparison.Ordinal) ? "Compiling the game's shaders for your GPU" : "Preparing the model for the game's renderer";

    public float Progress => -1f;

    protected abstract bool Available { get; }

    protected virtual bool DrawsCheaplyWhileMoving => false;

    // Changes when a setting of the subclass's own changes the picture.
    protected virtual int LookVersion => 0;

    // The names of the shapes to draw: the document's while the open model covers it, and until then those it last did.
    protected string[] Shapes => _model.Shapes;

    // Reads what it needs of the document now and returns the preparation, which runs on a worker and returns what loads the model.
    protected abstract Func<CancellationToken, ModelLoads> Opening(ModelDocument document, string romfs);

    // Reads what the picture depends on now and returns the job that draws it into a texture on the render thread.
    protected abstract Action<uint> Picture(OrbitCamera camera, int width, int height, bool cheap);

    // Lets go of the opened model and its preparer; runs on the render thread.
    protected abstract void Close();

    // Lets go of the thumbnails' copy; runs on its thread.
    protected abstract void CloseThumbnails();

    protected abstract void ForgetPreviews();

    protected abstract CataloguePictures NewCatalogue(ISharedContexts contexts);

    // What a preparation says it is doing; once a model is up, the status stays as it is.
    protected void Report(string status)
    {
        if (_preparations.Loaded is null) _status = status;
    }

    // The names of the materials of a model left out, as the document is now and its pose has them.
    protected string[] HiddenNames(int model) => _names.Hidden(Document, _model.State, model);

    // The pose to draw a model in, by names, with the parameters changed since it was prepared; null when there is neither.
    protected NamedPose? Posed(int model) => _names.Posed(Document, _model.State, model);

    public void Pose(PosedFrame? frame) => _names.Pose(frame);

    public void Preview(ModelDocument? shown) => _names.Preview(shown);

    public void DocumentChanged(ModelDocument? document)
    {
        Document = document;
        Reopen();
    }

    // The model is prepared again the next time something is drawn.
    private void Reopen()
    {
        _thread?.Clear();
        _preparations.Forget();
        Thumbnails.Forget();
        _failed = false;
        _pictures.Reset();
        _model.Forget();
        _status = "";
        _failures.Forget();
        _names.Pose(null);
        _names.Preview(null);
        ForgetPreviews();
    }

    // The preparers hold the cache open, so they are ended (after whatever is being done) and started again by the next drawing.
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
        // A picture that failed is tried again now that the model has changed.
        if (_failed) (_failed, _status) = (false, "");
        _names.Preview(null);
    }

    public void SetHiddenMaterials(IReadOnlyCollection<MaterialSelection> materials) => _names.Hide(materials);

    // True when there is a model to draw; otherwise the status says what is missing or being made.
    protected bool Ready()
    {
        if (Document is null)
        {
            _status = "Open a model to see its decompiled view.";
            return false;
        }

        if (_failed) return false;
        Follow(Document);
        return _model.State is not null;
    }

    // Takes up a model loaded since the last look, and prepares one when the document has gone beyond what the open model was prepared from.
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

        bool first = _model.State is null;
        _status = first ? "Preparing the model for the game's renderer" : "Updating the shaded view";
        // The thread is made here, on the window's thread, before a worker has a load to post to it.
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

    // Whether the renderer draws this model of a file.
    protected virtual bool Draws(int model) => model == 0;

    // The document pictures show, which is the opened one but while a value is previewed; for use once there is a document.
    protected ModelDocument Shown => _names.Shown(Document)!;

    // True when the thumbnails' copy holds this material; asking has the copy brought up to the viewport's model.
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
