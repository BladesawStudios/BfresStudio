using System.Collections.Concurrent;
using BfresStudio.Import;

namespace BfresStudio.Shaded.King;

/// <summary>Draws the opened Tears of the Kingdom or Breath of the Wild model with the game's own shaders through KingRenderingSharp and hands the picture to the studio's viewport.</summary>
/// <remarks>
/// The renderer is a process of its own (see <see cref="SnapshotClient"/>); everything it is asked runs on one background thread, so the interface never waits for it. The model is prepared
/// from the file as it is now, edits that the preparation does not cover prepare it again, and a camera that keeps moving asks for one picture at a time: <see cref="Render"/> returns the
/// last picture finished, and the same object until a newer one is. The renderer draws with the game's own lighting, so the studio's lighting sliders do not apply to it.
/// </remarks>
public sealed class KingShadedView : IShadedProvider, IDisposable
{
    private const int PreviewSize = 192;

    private readonly StudioSettings _settings;
    private readonly SnapshotClient _client = new();
    private readonly SerialWorker _worker;
    private readonly ConcurrentDictionary<string, ShadedFrame> _previews = new();
    private readonly HashSet<string> _previewsAsked = [];
    private ModelDocument? _document;
    private PreparedCoverage? _coverage;
    private volatile string _status = "";
    private volatile bool _ready, _failed;
    private bool _opening;
    private int _generation;
    private ShadedFrame? _frame;
    private (System.Numerics.Matrix4x4 View, float Fov, int Width, int Height, int Hidden) _asked;
    private string[] _hidden = [];
    private int _hiddenVersion;

    public KingShadedView(StudioSettings settings)
    {
        _settings = settings;
        _worker = new SerialWorker(e =>
        {
            _failed = true;
            _status = $"Could not draw the model: {e.Message}";
        });
    }

    public string Status => _status;

    public bool Busy => !_failed && _document is not null && (_opening && !_ready || _frame is null && _worker.Pending > 0);

    public string Activity => _ready ? "Drawing with the game's renderer" : "Preparing the model for the game's renderer";

    public float Progress => -1f;

    public void DocumentChanged(ModelDocument? document)
    {
        _document = document;
        Reopen();
    }

    // The model is prepared again the next time something is drawn.
    private void Reopen()
    {
        _generation++;
        _worker.Clear();
        _ready = _failed = _opening = false;
        _frame = null;
        _asked = default;
        _coverage = null;
        _previews.Clear();
        _previewsAsked.Clear();
        _status = "";
    }

    // The renderer process holds the cache open, so it is ended (after whatever it is doing) and started again by the next drawing.
    public void ReleaseCache()
    {
        Reopen();
        using ManualResetEventSlim done = new();
        _worker.Post(() =>
        {
            try { _client.Stop(); }
            finally { done.Set(); }
        });
        done.Wait(TimeSpan.FromSeconds(20));
    }

    public void DocumentEdited(ModelDocument document)
    {
        _document = document;
        if (_coverage is { } coverage && !coverage.Covers(PreparedCoverage.Of(document)))
        {
            Reopen();
            return;
        }

        _hiddenVersion++;
        _previews.Clear();
        _previewsAsked.Clear();
    }

    public void SetHiddenMaterials(IReadOnlyCollection<int> materials)
    {
        ModelData? model = _document is { Models.Count: > 0 } ? _document.Models[0] : null;
        string[] names = model is null ? [] : [.. materials.Where(i => (uint)i < (uint)model.Materials.Count).Select(i => model.Materials[i].Name).Order(StringComparer.Ordinal)];
        if (names.SequenceEqual(_hidden)) return;
        _hidden = names;
        _hiddenVersion++;
    }

    // True when everything needed to draw exists; otherwise the status says what is missing or being made.
    private bool Ready()
    {
        if (_document is null)
        {
            _status = "Open a model to see it shaded.";
            return false;
        }

        if (_failed) return false;
        if (!_ready && !_opening) Open();
        return _ready;
    }

    private void Open()
    {
        ModelDocument document = _document!;
        string? romfs = GameFolders.Find(document.Path) ?? _settings.RomfsPaths.FirstOrDefault(GameFolders.Is);
        if (romfs is null)
        {
            _status = "Add the game's romfs folder in Preferences > Game to use Shaded.";
            return;
        }

        if (!SnapshotClient.Available)
        {
            _status = "The game renderer is not installed beside the studio.";
            return;
        }

        _opening = true;
        _status = "Preparing the model for the game's renderer";
        _coverage = PreparedCoverage.Of(document);
        ShadedGame game = GameFolders.Of(romfs);
        // A model with edits that are not saved is prepared from the file as it would be written, so what is drawn is what the document shows.
        byte[]? edited = document.Editor is { Dirty: true } editor ? editor.Write() : null;
        string path = document.Path;
        IReadOnlyList<string> sources = _settings.RomfsPaths;
        int generation = _generation;
        _worker.Post(() =>
        {
            (string name, string file) = KingModelSource.Write(game, path, edited ?? ModelFiles.ReadBytes(path, sources));
            _client.Open(game, romfs, KingModelSource.Cache(game), name, file, step => _status = step);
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
        var key = (camera.View, camera.FovDegrees, width, height, _hiddenVersion);
        if (key != _asked)
        {
            _asked = key;
            OrbitCamera copy = new() { Target = camera.Target, Distance = camera.Distance, Yaw = camera.Yaw, Pitch = camera.Pitch, FovDegrees = camera.FovDegrees, NearPlane = camera.NearPlane, FarPlane = camera.FarPlane };
            string[] hidden = _hidden;
            int generation = _generation;
            _worker.Post(() =>
            {
                _client.Hide(hidden);
                ShadedFrame frame = _client.Render(copy, width, height);
                if (generation == _generation) _frame = frame;
            }, "render");
        }

        return _frame;
    }

    public ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape)
    {
        if (_document is null || model != 0 || model >= _document.Models.Count || (uint)material >= (uint)_document.Models[0].Materials.Count) return null;
        string name = _document.Models[0].Materials[material].Name;
        if (_previews.TryGetValue(name, out ShadedFrame? cached)) return cached;
        if (!Ready() || !_previewsAsked.Add(name)) return null;
        int generation = _generation;
        _worker.Post(() =>
        {
            ShadedFrame frame = _client.Preview(name, PreviewSize, PreviewSize);
            if (generation == _generation) _previews[name] = frame;
        }, "preview:" + name);
        return null;
    }

    public void Dispose()
    {
        _worker.Dispose();
        _client.Dispose();
    }
}
