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

    // A copy that cannot be loaded is passed to failed. The loads are posted to the render thread, unless another way to run them is given.
    public ThumbnailModel(Func<RenderThread> start, Action<Exception> failed, Action<Action>? post = null)
    {
        _start = start;
        _failed = failed;
        _loads = new ModelPreparations(post ?? (job => Renderer.Post(job)));
    }

    public RenderThread Renderer => _thread ??= _start();

    // What the copy was prepared from, or null while there is none.
    public PreparedState? Loaded => _loads.Loaded;

    // True while a copy is being read from the cache, which nothing may rewrite meanwhile.
    public bool Loading => _loads.Running;

    public void Offer(PreparedState state, Action<CancellationToken> load) => _offered = new Offered(state, load);

    // Loads the offered copy if it is of the model given, the one the viewport shows.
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

    public bool Has(string material) => Loaded?.Has(material) == true;

    // What a thumbnail of this material of the document's first model is drawn from now.
    public MaterialStamp Stamp(ModelDocument document, int material) => MaterialStamp.Of(Loaded, document.Models[0], material);

    // The pose that writes the parameters the document has changed since the copy was prepared, or null when it has changed none.
    public NamedPose? Changes(ModelDocument document) =>
        NamedPose.Over(null, Loaded is { } loaded ? ParameterChanges.Between(loaded.Materials, document.Models[0].Materials) : []);

    // Gives up the copy and what is waiting to be drawn, for another file.
    public void Forget()
    {
        _thread?.Clear();
        _offered = null;
        _loads.Forget();
    }

    // Forgets the copy and has it closed on its thread, once any load has ended.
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
