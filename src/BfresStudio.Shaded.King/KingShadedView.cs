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

    // The Add Material window's pictures: a renderer process of its own so the viewport's model is left as it is.
    private const int CatalogueSize = 320;
    private readonly SnapshotClient _catalogueClient = new();
    private readonly SerialWorker _catalogueWorker;
    private readonly ConcurrentDictionary<string, ShadedFrame> _cataloguePictures = new();
    private string? _catalogueQueued;
    private CancellationTokenSource? _catalogueCancel;
    private string? _catalogueOpen;
    private volatile string _catalogueNote = "";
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
        _catalogueWorker = new SerialWorker(e => _catalogueNote = $"Could not draw it: {e.Message}");
    }

    public string CatalogueNote => _catalogueNote;

    public ShadedFrame? CataloguePreview(CataloguePreviewRequest request)
    {
        string key = request.Key;
        if (_cataloguePictures.TryGetValue(key, out ShadedFrame? known)) return known;
        if (!SnapshotClient.Available)
        {
            _catalogueNote = "The game renderer is not installed beside the studio.";
            return null;
        }

        // Asking again for the picture being made does nothing; asking for another replaces whatever has not started yet.
        if (_catalogueQueued == key) return null;
        string? romfs = GameFolders.Find(request.ModelPath) ?? _settings.RomfsPaths.FirstOrDefault(GameFolders.Is);
        if (romfs is null)
        {
            _catalogueNote = "Add the game's romfs folder in Preferences > Game to see previews.";
            return null;
        }

        ShadedGame game = GameFolders.Of(romfs);
        if (game is not (ShadedGame.Botw or ShadedGame.Totk))
        {
            _catalogueNote = "No preview for this game.";
            return null;
        }

        // Another picture asked for while one is being made gives that one up: its preparation is stopped where it is and what it made is deleted.
        _catalogueCancel?.Cancel();
        CancellationTokenSource cancel = _catalogueCancel = new();
        CancellationToken token = cancel.Token;
        _catalogueQueued = key;
        _catalogueNote = "Preparing the preview...";
        IReadOnlyList<string> sources = _settings.RomfsPaths;
        _catalogueWorker.Post(() =>
        {
            string? opening = null;
            try
            {
                token.ThrowIfCancellationRequested();
                (ModelDocument document, string material) = CataloguePreviewModel.Build(request, sources);
                token.ThrowIfCancellationRequested();
                string[] others = [.. document.Models[0].Materials.Select(m => m.Name).Where(n => n != material).Distinct()];
                byte[] plain = document.Editor is { Dirty: true } editor ? editor.Write() : ModelFiles.ReadBytes(document.Path, sources);
                bool known = KingModelSource.Prepared(game, $"{KingModelSource.StemOf(document.Path)}-{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(plain))[..12]}");
                (string name, string file) = KingModelSource.Write(game, document.Path, plain);
                token.ThrowIfCancellationRequested();
                if (_catalogueOpen != name)
                {
                    _catalogueOpen = null;
                    if (!known) opening = name;
                    // Preparing is the long part: giving the picture up ends the renderer, which stops it at once.
                    using (token.Register(_catalogueClient.Abort))
                        _catalogueClient.Open(game, romfs, KingModelSource.Cache(game), name, file, step => _catalogueNote = step);
                    opening = null;
                    _catalogueOpen = name;
                }

                token.ThrowIfCancellationRequested();
                _catalogueClient.SetFieldHaze(false);
                _catalogueClient.Hide(others);
                int materialIndex = document.Models[0].Materials.ToList().FindIndex(m => m.Name == material);
                List<ShapeData> shapes = materialIndex >= 0
                    ? [.. document.Models[0].Shapes.Where(s => s.MaterialIndex == materialIndex && s.Indices.Length > 0)]
                    : [];
                (System.Numerics.Vector3 min, System.Numerics.Vector3 max) = shapes.Count > 0
                    ? (shapes.Select(s => s.Min).Aggregate(System.Numerics.Vector3.Min), shapes.Select(s => s.Max).Aggregate(System.Numerics.Vector3.Max))
                    : _catalogueClient.Bounds();
                OrbitCamera camera = new();
                float radius = MathF.Max(System.Numerics.Vector3.Distance(min, max) / 2f, 1e-3f);
                camera.Frame((min + max) / 2f, radius);
                camera.Distance *= 0.85f;
                camera.NearPlane = MathF.Max(camera.Distance * 0.05f, 0.01f);
                camera.FarPlane = MathF.Max(camera.Distance + radius * 3f, 100f);
                token.ThrowIfCancellationRequested();
                _cataloguePictures[key] = _catalogueClient.Render(camera, CatalogueSize, CatalogueSize);
                if (_cataloguePictures.Count > 48) foreach (string old in _cataloguePictures.Keys.Where(k => k != key).Take(_cataloguePictures.Count - 32).ToList()) _cataloguePictures.TryRemove(old, out _);
                _catalogueNote = "";
            }
            catch (Exception e) when (token.IsCancellationRequested && e is OperationCanceledException or InvalidOperationException or IOException)
            {
                // Given up for another picture: the renderer, if it was stopped in the middle of preparing, has not finished what it made, so that is deleted.
                _catalogueOpen = null;
                if (opening is not null)
                {
                    _catalogueClient.Stop();
                    KingModelSource.Discard(game, opening);
                }
            }
        }, "catalogue");
        return null;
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
        _catalogueWorker.Clear();
        _catalogueQueued = null;
        _cataloguePictures.Clear();
        using ManualResetEventSlim stopped = new();
        _catalogueWorker.Post(() =>
        {
            try { _catalogueOpen = null; _catalogueClient.Stop(); }
            finally { stopped.Set(); }
        });
        stopped.Wait(TimeSpan.FromSeconds(20));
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
            _status = "Open a model to see its decompiled view.";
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
            _status = "Add the game's romfs folder in Preferences > Game to use the decompiled view.";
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
            OrbitCamera copy = camera.PerspectiveCopy();
            string[] hidden = _hidden;
            int generation = _generation;
            _worker.Post(() =>
            {
                _client.Hide(hidden);
                ShadedFrame frame = _client.Render(copy, width, height) with { Camera = copy };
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
        _catalogueWorker.Dispose();
        _catalogueClient.Dispose();
    }
}
