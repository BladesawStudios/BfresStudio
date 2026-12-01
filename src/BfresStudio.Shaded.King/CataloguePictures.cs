using System.Collections.Concurrent;
using BfresStudio.Import;
using BfresStudio.Rendering;

namespace BfresStudio.Shaded.King;

/// <summary>Makes the Add Material window's pictures on a render thread of their own, so the viewport's model is left as it is.</summary>
/// <remarks>
/// A subclass says how its renderer draws one. Asking again for the picture being made does nothing; asking for another gives that one up, which stops its preparation, and only the latest ask
/// is kept. Finished pictures are kept up to a limit.
/// </remarks>
internal abstract class CataloguePictures : IDisposable
{
    protected const int Size = 320;
    private const int Most = 48, Kept = 32;

    private readonly ISharedContexts _contexts;
    private readonly string _name;
    private readonly ConcurrentDictionary<string, ShadedFrame> _pictures = new();
    private RenderThread? _thread;
    private string? _queued;
    private CancellationTokenSource? _cancel;
    private volatile string _note = "";

    protected static byte[] AsWritten(ModelDocument document, IEnumerable<string> sources) =>
        document.Editor is { Dirty: true } editor ? editor.Write() : ModelFiles.ReadBytes(document.Path, sources);

    protected CataloguePictures(StudioSettings settings, ISharedContexts contexts, string name)
    {
        Settings = settings;
        _contexts = contexts;
        _name = name;
    }

    protected StudioSettings Settings { get; }

    protected RenderThread Renderer => _thread ??= new RenderThread(_contexts, _name, e => _note = $"Could not draw it: {e.Message}");

    public string Note => _note;

    protected abstract bool Available { get; }

    // Null when this renderer can draw from the romfs.
    protected virtual string? Refusal(string romfs) => null;

    // Reads dependencies now; the returned job runs on the render thread.
    protected abstract Func<CancellationToken, ShadedFrame> Job(CataloguePreviewRequest request, string romfs);

    // Runs on the render thread.
    protected abstract void Close();

    protected void Report(string note) => _note = note;

    public ShadedFrame? Get(CataloguePreviewRequest request)
    {
        string key = request.Key;
        if (_pictures.TryGetValue(key, out ShadedFrame? known)) return known;
        if (!Available)
        {
            _note = "The game renderer is not installed beside the studio.";
            return null;
        }

        if (_queued == key) return null;
        string? romfs = GameFolders.Find(request.ModelPath) ?? Settings.RomfsPaths.FirstOrDefault(GameFolders.Is);
        if ((romfs is null ? "Add the game's romfs folder in Preferences > Game to see previews." : Refusal(romfs)) is { } refusal)
        {
            _note = refusal;
            return null;
        }

        _cancel?.Cancel();
        CancellationToken token = (_cancel = new CancellationTokenSource()).Token;
        _queued = key;
        _note = "Preparing the preview...";
        Func<CancellationToken, ShadedFrame> job = Job(request, romfs!);
        Renderer.Post(() => Make(key, job, token), "catalogue");
        return null;
    }

    private void Make(string key, Func<CancellationToken, ShadedFrame> job, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            _pictures[key] = job(token);
            if (_pictures.Count > Most)
                foreach (string old in _pictures.Keys.Where(k => k != key).Take(_pictures.Count - Kept).ToList()) _pictures.TryRemove(old, out _);
            _note = "";
        }
        catch (Exception e) when (token.IsCancellationRequested && e is OperationCanceledException or InvalidOperationException or IOException)
        {
            // The replacing picture reports its own status.
        }
    }

    public void Release(TimeSpan limit)
    {
        _cancel?.Cancel();
        _thread?.Clear();
        _queued = null;
        _pictures.Clear();
        _thread?.Run(Close, limit);
    }

    public void Dispose()
    {
        _cancel?.Cancel();
        _thread?.Dispose();
    }
}
