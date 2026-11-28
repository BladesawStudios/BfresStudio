using System.Collections.Concurrent;
using System.Numerics;
using BfresStudio.Import;
using BfresStudio.Shaded.King;

namespace BfresStudio.Shaded;

/// <summary>Draws the opened Ocarina of Time model with the game's own shaders through OwlRenderingSharp and hands the picture to the studio's viewport.</summary>
/// <remarks>
/// As for KingShadedView, the renderer is a process of its own (see <see cref="OwlClient"/>, which prepares the model in yet another that it keeps), and everything it is asked runs on one background
/// thread, so the interface never waits for it. The model is prepared from the file as it is now, and edits the preparation does not cover prepare it again. A camera that keeps moving asks for one
/// picture at a time: <see cref="Render"/> returns the last picture finished, and the same object until a newer one is. While the camera moves the picture can be drawn half size with one sample (the
/// faster preview, when the user has turned it on) and is drawn at full size once the camera has been still for a moment.
/// </remarks>
public sealed class OwlShadedView : IShadedProvider, IDisposable
{
    private const long SettleMilliseconds = 160, PreviewSettleMilliseconds = 350;
    private const int PreviewSize = 192, CatalogueSize = 320;

    private readonly StudioSettings _settings;
    private readonly ShadedSettings _look;
    private readonly OwlClient _client = new();
    private readonly SerialWorker _worker;
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private ModelDocument? _document;
    private PreparedCoverage? _coverage;
    private volatile string _status = "";
    private volatile bool _ready, _failed;
    private bool _opening;
    private int _generation;
    private volatile ShadedFrame? _frame;
    private bool _frameIsFine;
    private (Matrix4x4 View, float Fov, int Width, int Height, int Hidden, int Look) _asked;
    private long _changedAt;
    private IReadOnlyCollection<int> _hidden = [];
    private int _hiddenVersion;

    // One picture per material, kept; it is drawn again once the lighting sliders have been still for a moment.
    private readonly ConcurrentDictionary<(string Material, PreviewShape Shape), (int Look, ShadedFrame Frame)> _previews = new();
    private readonly HashSet<(string Material, PreviewShape Shape, int Look)> _previewsAsked = [];
    private int _lookSeen = -1;
    private long _lookChangedAt;

    // The Add Material window's pictures: a renderer process of its own so the viewport's model is left as it is.
    private readonly OwlClient _catalogueClient = new();
    private readonly SerialWorker _catalogueWorker;
    private readonly ConcurrentDictionary<string, ShadedFrame> _cataloguePictures = new();
    private string? _catalogueQueued, _catalogueOpen;
    private CancellationTokenSource? _catalogueCancel;
    private volatile string _catalogueNote = "";

    public OwlShadedView(StudioSettings settings, ShadedSettings look)
    {
        _settings = settings;
        _look = look;
        _worker = new SerialWorker(e =>
        {
            _failed = true;
            _status = $"Could not draw the model: {e.Message}";
        });
        _catalogueWorker = new SerialWorker(e => _catalogueNote = $"Could not draw it: {e.Message}");
    }

    public string Status => _status;

    public bool Busy => !_failed && _document is not null && (_opening && !_ready || _frame is null && _worker.Pending > 0);

    public string Activity => !_ready ? (_status.StartsWith("Compiling", StringComparison.Ordinal) ? "Compiling the game's shaders for your GPU" : "Preparing the model for the game's renderer") : "Drawing with the game's renderer";

    public float Progress => -1f;

    public string CatalogueNote => _catalogueNote;

    // The romfs the opened file sits in, else the first romfs path in Preferences that is a game folder.
    private string? Romfs() => (_document is null ? null : ModelFiles.FindRomfs(_document.Path)) ?? _settings.RomfsPaths.FirstOrDefault(ModelFiles.HasDictionaries);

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
        _frameIsFine = false;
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
        // The pictures kept for the grid were drawn with shapes that may be gone (or back).
        _previews.Clear();
        _previewsAsked.Clear();
    }

    public void SetHiddenMaterials(IReadOnlyCollection<int> materials)
    {
        if (materials.Count == _hidden.Count && materials.All(_hidden.Contains)) return;
        _hidden = materials;
        _hiddenVersion++;
    }

    // The names of the hidden materials and of the shapes the document has now: the server draws the shapes in the second set whose material is not in the first.
    private (string[] Hidden, string[] Shapes) Visibility()
    {
        ModelData? model = _document is { Models.Count: > 0 } ? _document.Models[0] : null;
        if (model is null) return ([], []);
        return ([.. _hidden.Where(i => (uint)i < (uint)model.Materials.Count).Select(i => model.Materials[i].Name)], [.. model.Shapes.Select(s => s.Name)]);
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
        if (Romfs() is not { } romfs)
        {
            _status = "Add the game's romfs folder in Preferences > Game to use the decompiled view.";
            return;
        }

        if (!OwlClient.Available)
        {
            _status = "The game renderer is not installed beside the studio.";
            return;
        }

        _opening = true;
        _status = "Preparing the model for the game's renderer";
        _coverage = PreparedCoverage.Of(document);
        // A model with edits that are not saved is prepared from the file as it would be written, so what is drawn is what the document shows.
        byte[]? edited = document.Editor is { Dirty: true } editor ? editor.Write() : null;
        string path = document.Path, look = OwlClient.LookLine(_look);
        IReadOnlyList<string> sources = _settings.RomfsPaths;
        int generation = _generation;
        _worker.Post(() =>
        {
            string? editedFile = WriteEdited(edited);
            try
            {
                _client.Look(look);
                _client.Open(romfs, Path.GetFileNameWithoutExtension(path), path, sources, editedFile, step => _status = step);
            }
            finally
            {
                DeleteQuietly(editedFile);
            }

            if (generation != _generation) return;
            _ready = true;
            _status = "";
        });
    }

    private static string? WriteEdited(byte[]? edited)
    {
        if (edited is null) return null;
        Directory.CreateDirectory(OwlClient.Cache);
        string file = Path.Combine(OwlClient.Cache, "edited-" + Guid.NewGuid().ToString("N") + ".bfres");
        File.WriteAllBytes(file, edited);
        return file;
    }

    private static void DeleteQuietly(string? file)
    {
        if (file is null) return;
        try { File.Delete(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public ShadedFrame? Render(OrbitCamera camera, int width, int height)
    {
        if (!Ready()) return null;
        width = Math.Max(width, 16);
        height = Math.Max(height, 16);
        var key = (camera.View, camera.FovDegrees, width, height, _hiddenVersion, _look.Version);
        bool changed = key != _asked || _frame is null && _worker.Pending == 0;
        if (changed)
        {
            _asked = key;
            _changedAt = _clock.ElapsedMilliseconds;
            // The cheaper moving picture is something the user opts into; with it off every picture is full size.
            Post(camera, width, height, cheap: _settings.FastShadedPreview);
        }
        else if (!_frameIsFine && _frame is not null && _clock.ElapsedMilliseconds - _changedAt >= SettleMilliseconds && _worker.Pending == 0)
        {
            Post(camera, width, height, cheap: false);
        }

        return _frame;
    }

    private void Post(OrbitCamera camera, int width, int height, bool cheap)
    {
        OrbitCamera copy = new() { Target = camera.Target, Distance = camera.Distance, Yaw = camera.Yaw, Pitch = camera.Pitch, FovDegrees = camera.FovDegrees, NearPlane = camera.NearPlane, FarPlane = camera.FarPlane };
        (string[] hidden, string[] shapes) = Visibility();
        string look = OwlClient.LookLine(_look);
        int w = cheap ? Math.Max(16, width / 2) : width, h = cheap ? Math.Max(16, height / 2) : height, generation = _generation;
        _worker.Post(() =>
        {
            _client.Look(look);
            _client.Hide(hidden, shapes);
            ShadedFrame frame = _client.Render(copy, w, h, cheap ? 1 : 2);
            if (generation != _generation) return;
            _frame = frame;
            _frameIsFine = !cheap;
        }, "render");
    }

    private static readonly (Vector3 Eye, Vector3 Target, float Fov, float Near, float Far)? NoCamera = null;

    // A three-quarter view from the front, right and above, at the distance that fits the shapes' bounding sphere.
    private static (Vector3 Eye, Vector3 Target, float Fov, float Near, float Far)? PreviewCamera(ModelData model, int material)
    {
        List<ShapeData> shapes = [.. model.Shapes.Where(s => s.MaterialIndex == material && s.Indices.Length > 0)];
        if (shapes.Count == 0) return NoCamera;
        Vector3 min = shapes.Select(s => s.Min).Aggregate(Vector3.Min), max = shapes.Select(s => s.Max).Aggregate(Vector3.Max);
        Vector3 center = (min + max) / 2f;
        float radius = MathF.Max((max - min).Length() / 2f, 1e-3f), fovDegrees = 30f, distance = radius / MathF.Sin(float.DegreesToRadians(fovDegrees) / 2f) * 1.05f;
        return (center + Vector3.Normalize(new Vector3(0.55f, 0.4f, 1f)) * distance, center, fovDegrees, MathF.Max(distance * 0.1f, 0.01f), distance + radius * 3f);
    }

    // The thumbnails of a whole grid ask in one frame; each is posted once and the pictures come back as they are drawn. While the lighting sliders move the old picture stays up; once they have been
    // still for a moment it is drawn again.
    public ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape)
    {
        if (_document is null || model != 0 || model >= _document.Models.Count || (uint)material >= (uint)_document.Models[0].Materials.Count) return null;
        ModelData data = _document.Models[0];
        string name = data.Materials[material].Name;
        if (_look.Version != _lookSeen)
        {
            _lookSeen = _look.Version;
            _lookChangedAt = _clock.ElapsedMilliseconds;
        }

        // A material no shape uses (after an import that replaced the objects) has nothing to show as a mesh, so it is drawn as a sphere on any shape's vertex layout.
        if (!data.Shapes.Any(s => s.MaterialIndex == material && s.Indices.Length > 0)) shape = PreviewShape.Sphere;
        _previews.TryGetValue((name, shape), out var cached);
        if (cached.Frame is not null && (cached.Look == _look.Version || _clock.ElapsedMilliseconds - _lookChangedAt < PreviewSettleMilliseconds)) return cached.Frame;
        if (!Ready()) return cached.Frame;
        (Vector3 Eye, Vector3 Target, float Fov, float Near, float Far)? mesh = shape == PreviewShape.Mesh ? PreviewCamera(data, material) : null;
        if (shape == PreviewShape.Mesh && mesh is null) return cached.Frame;
        if (shape == PreviewShape.Sphere && data.Shapes.Count == 0)
        {
            _status = "No shape uses this material.";
            return null;
        }

        int look = _look.Version, generation = _generation;
        if (!_previewsAsked.Add((name, shape, look))) return cached.Frame;
        (string[] hidden, string[] shapes) = Visibility();
        string line = OwlClient.LookLine(_look);
        _worker.Post(() =>
        {
            _client.Look(line);
            _client.Hide(hidden, shapes);
            ShadedFrame frame = _client.Preview(name, PreviewSize, mesh);
            if (generation == _generation) _previews[(name, shape)] = (look, frame);
        }, $"preview:{name}:{shape}");
        return cached.Frame;
    }

    public ShadedFrame? CataloguePreview(CataloguePreviewRequest request)
    {
        string key = request.Key;
        if (_cataloguePictures.TryGetValue(key, out ShadedFrame? known)) return known;
        if (!OwlClient.Available)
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

        // Another picture asked for while one is being made gives that one up: its preparation is stopped where it is.
        _catalogueCancel?.Cancel();
        CancellationTokenSource cancel = _catalogueCancel = new();
        CancellationToken token = cancel.Token;
        _catalogueQueued = key;
        _catalogueNote = "Preparing the preview...";
        IReadOnlyList<string> sources = _settings.RomfsPaths;
        string look = OwlClient.LookLine(_look);
        _catalogueWorker.Post(() =>
        {
            string? editedFile = null;
            try
            {
                token.ThrowIfCancellationRequested();
                (ModelDocument document, string material) = CataloguePreviewModel.Build(request, sources);
                token.ThrowIfCancellationRequested();
                byte[] plain = document.Editor is { Dirty: true } editor ? editor.Write() : ModelFiles.ReadBytes(document.Path, sources);
                string identity = document.Path + "|" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(plain));
                if (_catalogueOpen != identity)
                {
                    _catalogueOpen = null;
                    editedFile = WriteEdited(plain);
                    // Preparing is the long part: giving the picture up ends the renderer, which stops it at once.
                    using (token.Register(_catalogueClient.Abort))
                    {
                        _catalogueClient.Look(look);
                        _catalogueClient.Open(romfs, Path.GetFileNameWithoutExtension(document.Path), document.Path, sources, editedFile, step => _catalogueNote = step);
                    }

                    _catalogueOpen = identity;
                }

                token.ThrowIfCancellationRequested();
                ModelData data = document.Models[0];
                int index = data.Materials.ToList().FindIndex(m => m.Name == material);
                if (index < 0) throw new InvalidOperationException("The material is not in its model.");
                _catalogueClient.Look(look);
                _catalogueClient.Hide([], [.. data.Shapes.Select(s => s.Name)]);
                (Vector3 Eye, Vector3 Target, float Fov, float Near, float Far)? mesh = PreviewCamera(data, index);
                _cataloguePictures[key] = _catalogueClient.Preview(material, CatalogueSize, mesh);
                if (_cataloguePictures.Count > 48) foreach (string old in _cataloguePictures.Keys.Where(k => k != key).Take(_cataloguePictures.Count - 32).ToList()) _cataloguePictures.TryRemove(old, out _);
                _catalogueNote = "";
            }
            catch (Exception e) when (token.IsCancellationRequested && e is OperationCanceledException or InvalidOperationException or IOException)
            {
                // Given up for another picture; the renderer, if it was stopped in the middle of preparing, is started again by the next one.
                _catalogueOpen = null;
            }
            finally
            {
                DeleteQuietly(editedFile);
            }
        }, "catalogue");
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
