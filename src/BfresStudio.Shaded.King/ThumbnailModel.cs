namespace BfresStudio.Shaded.King;

/// <summary>The copy of the open model that material thumbnails are drawn from, on a render thread of its own, so neither they nor the viewport wait for the other.</summary>
/// <remarks>
/// A preparation offers its copy, and <see cref="Follow"/> loads it once a thumbnail is asked for and the viewport shows that model; the copy before is drawn from until then. The thread is started by
/// the first use of <see cref="Renderer"/>, which like every member but <see cref="Offer"/> is for the window's thread.
/// </remarks>
internal sealed class ThumbnailModel : IDisposable
{
    private sealed record Offered(PreparedState State, Action<CancellationToken> Load);

    private readonly Func<RenderThread> _start;
    private readonly Action<Exception> _failed;
    private readonly ModelPreparations _loads;
    private volatile Offered? _offered;
    private RenderThread? _thread;

    public ThumbnailModel(Func<RenderThread> start, Action<Exception> failed, Action<Action>? post = null)
    {
        _start = start;
        _failed = failed;
        _loads = new ModelPreparations(post ?? (job => Renderer.Post(job)));
    }

    public RenderThread Renderer => _thread ??= _start();

    public PreparedState? Loaded => _loads.Loaded;

    // Nothing may rewrite the cache while a copy loads.
    public bool Loading => _loads.Running;

    public void Offer(PreparedState state, Action<CancellationToken> load) => _offered = new Offered(state, load);

    public void Follow(PreparedState? shown)
    {
        if (_offered is not { } offered || !ReferenceEquals(offered.State, shown)) return;
        _offered = null;
        _loads.Start(offered.State, cancel => () => offered.Load(cancel), e =>
        {
            Console.Error.WriteLine(e);
            _failed(e);
        });
    }

    public bool Has(string model, string material) => Loaded?.Has(model, material) == true;

    public MaterialStamp Stamp(ModelDocument document, int model, int material) => MaterialStamp.Of(Loaded, document.Models[model], material);

    // Null when nothing changed.
    public NamedPose? Changes(ModelDocument document, int model) => NamedPose.Over(null, Loaded?.Changes(document.Models[model]) ?? []);

    public void Forget()
    {
        _thread?.Clear();
        _offered = null;
        _loads.Forget();
    }

    public void Release(Action close, TimeSpan limit)
    {
        Forget();
        _thread?.Run(() =>
        {
            _loads.Wait(limit);
            close();
        }, limit);
    }

    public void Dispose()
    {
        _loads.Forget();
        _thread?.Dispose();
    }
}
