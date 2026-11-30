using System.Diagnostics;
using System.Numerics;
using BfresStudio.Import;
using BfresStudio.Rendering;

namespace BfresStudio.Shaded.King;

/// <summary>Draws the opened model with a game's renderer on a background thread and hands the pictures to the viewport.</summary>
/// <remarks>
/// A subclass says how its renderer opens a model and draws it. The model is prepared from the file as it is now, and edits the preparation does not cover prepare it again. A camera that keeps
/// moving asks for one picture at a time: <see cref="Render"/> returns the last picture finished, and the same object until a newer one is, so the interface never waits. A subclass that
/// draws cheaply while the camera moves has the full picture drawn once the camera has been still for a moment.
/// </remarks>
internal abstract class RendererView : IShadedProvider, IDisposable
{
    private const long SettleMilliseconds = 160;
    private static readonly TimeSpan ReleaseLimit = TimeSpan.FromSeconds(20);

    private readonly ISharedContexts _contexts;
    private readonly string _name;
    private readonly SharedPictures _pictures;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private RenderThread? _thread;
    private CataloguePictures? _catalogue;
    private PreparedCoverage? _coverage;
    private volatile string _status = "";
    private volatile bool _ready, _failed, _fine;
    private bool _opening;
    private int _generation, _version;
    private (Matrix4x4 View, float Fov, int Width, int Height, int Version, bool Supersampling, bool Haze, int Look) _asked;
    private long _changedAt;
    private int[] _hidden = [];
    private PosedFrame? _pose;
    private NamedPose? _named;

    protected RendererView(StudioSettings settings, ISharedContexts contexts, string name)
    {
        Settings = settings;
        _contexts = contexts;
        _name = name;
        _pictures = new SharedPictures(contexts);
    }

    protected StudioSettings Settings { get; }

    protected ModelDocument? Document { get; private set; }

    // Created on first use, so a game that is never opened costs no context.
    protected RenderThread Renderer => _thread ??= new RenderThread(_contexts, _name, e =>
    {
        _failed = true;
        _status = $"Could not draw the model: {e.Message}";
    });

    public string Status => _status;

    public bool Busy => !_failed && Document is not null && (_opening && !_ready || _pictures.Empty && _thread?.Pending > 0);

    public string Activity => _ready ? "Drawing with the game's renderer"
        : _status.StartsWith("Compiling", StringComparison.Ordinal) ? "Compiling the game's shaders for your GPU" : "Preparing the model for the game's renderer";

    public float Progress => -1f;

    protected abstract bool Available { get; }

    protected virtual bool DrawsCheaplyWhileMoving => false;

    // Changes when a setting of the subclass's own changes the picture.
    protected virtual int LookVersion => 0;

    // Reads what it needs of the document now and returns the job that opens the model on the render thread.
    protected abstract Action Opening(ModelDocument document, string romfs);

    // Reads what the picture depends on now and returns the job that draws it into a texture on the render thread.
    protected abstract Action<uint> Picture(OrbitCamera camera, int width, int height, bool cheap);

    // Lets go of the opened model and its preparer; runs on the render thread.
    protected abstract void Close();

    protected abstract void ForgetPreviews();

    protected abstract CataloguePictures NewCatalogue(ISharedContexts contexts);

    protected void Report(string status) => _status = status;

    // The names of the materials of the first model left out, as the document is now and its pose has them.
    protected string[] HiddenNames()
    {
        if (Document is not { Models.Count: > 0 } document) return [];
        ModelData model = document.Models[0];
        HashSet<string> hidden = [.. _hidden.Where(i => (uint)i < (uint)model.Materials.Count).Select(i => model.Materials[i].Name)];
        foreach (var (material, seen) in Posed?.Visibility ?? new Dictionary<string, bool>())
            if (seen) hidden.Remove(material);
            else hidden.Add(material);
        return [.. hidden];
    }

    // The pose to draw in, by names, or null.
    protected NamedPose? Posed => _pose is null || Document is not { } document ? null : _named ??= NamedPose.Of(document, _pose);

    public void Pose(PosedFrame? frame)
    {
        if (ReferenceEquals(frame, _pose)) return;
        (_pose, _named) = (frame, null);
        _version++;
    }

    public void DocumentChanged(ModelDocument? document)
    {
        Document = document;
        Reopen();
    }

    // The model is prepared again the next time something is drawn.
    private void Reopen()
    {
        _generation++;
        _thread?.Clear();
        _ready = _failed = _opening = false;
        _pictures.Reset();
        _asked = default;
        _coverage = null;
        _status = "";
        (_pose, _named) = (null, null);
        ForgetPreviews();
    }

    // The preparers hold the cache open, so they are ended (after whatever is being done) and started again by the next drawing.
    public void ReleaseCache()
    {
        Reopen();
        _thread?.Run(Close, ReleaseLimit);
        _catalogue?.Release(ReleaseLimit);
    }

    public void DocumentEdited(ModelDocument document)
    {
        Document = document;
        if (_coverage is { } coverage && !coverage.Covers(PreparedCoverage.Of(document)))
        {
            Reopen();
            return;
        }

        _version++;
        _named = null;
        ForgetPreviews();
    }

    public void SetHiddenMaterials(IReadOnlyCollection<int> materials)
    {
        if (materials.Count == _hidden.Length && materials.All(_hidden.Contains)) return;
        _hidden = [.. materials];
        _version++;
    }

    // True when everything needed to draw exists; otherwise the status says what is missing or being made.
    protected bool Ready()
    {
        if (Document is null)
        {
            _status = "Open a model to see its decompiled view.";
            return false;
        }

        if (_failed) return false;
        if (!_ready && !_opening) Open(Document);
        return _ready;
    }

    private void Open(ModelDocument document)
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

        _opening = true;
        _status = "Preparing the model for the game's renderer";
        _coverage = PreparedCoverage.Of(document);
        Action open = Opening(document, romfs);
        int generation = _generation;
        Renderer.Post(() =>
        {
            open();
            if (generation != _generation) return;
            _ready = true;
            _status = "";
        });
    }

    public ShadedFrame? Render(OrbitCamera camera, int width, int height)
    {
        if (!Ready()) return null;
        width = Math.Max(width, 16);
        height = Math.Max(height, 16);
        var key = (camera.View, camera.FovDegrees, width, height, _version, Settings.Supersampling, Settings.FieldHaze, LookVersion);
        if (key != _asked || _pictures.Empty && Renderer.Pending == 0)
        {
            _asked = key;
            _changedAt = _clock.ElapsedMilliseconds;
            Post(camera, width, height, DrawsCheaplyWhileMoving);
        }
        else if (!_fine && !_pictures.Empty && _clock.ElapsedMilliseconds - _changedAt >= SettleMilliseconds && Renderer.Pending == 0)
        {
            Post(camera, width, height, cheap: false);
        }

        return _pictures.Latest();
    }

    // A cheap picture is half the size on each side.
    private void Post(OrbitCamera camera, int width, int height, bool cheap)
    {
        OrbitCamera copy = camera.PerspectiveCopy();
        int w = cheap ? Math.Max(16, width / 2) : width, h = cheap ? Math.Max(16, height / 2) : height, generation = _pictures.Generation;
        Action<uint> draw = Picture(copy, w, h, cheap);
        RenderThread thread = Renderer;
        thread.Post(() =>
        {
            _pictures.Draw(thread.Gl, generation, copy, w, h, draw);
            _fine = !cheap;
        }, "render");
    }

    public abstract ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape);

    protected bool HasMaterial(int model, int material) => Document is { } document && model == 0 && document.Models.Count > 0 && (uint)material < (uint)document.Models[0].Materials.Count;

    public ShadedFrame? CataloguePreview(CataloguePreviewRequest request) => (_catalogue ??= NewCatalogue(_contexts)).Get(request);

    public string CatalogueNote => _catalogue?.Note ?? "";

    public void Dispose()
    {
        _thread?.Dispose();
        _catalogue?.Dispose();
    }
}
