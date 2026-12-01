namespace BfresStudio.Shaded.King;

/// <summary>Prepares models away from the render thread, one at a time, and has each loaded on it.</summary>
/// <remarks>
/// <see cref="Loaded"/> only changes once a newer model loads, so the old one stays on failure. <see cref="Forget"/> drops everything for another file. Loads run via <paramref name="onRenderer"/>;
/// the rest on the window thread.
/// </remarks>
internal sealed class ModelPreparations(Action<Action> onRenderer)
{
    private readonly Lock _gate = new();
    private CancellationTokenSource _cancel = new();
    private Task _last = Task.CompletedTask;
    private volatile PreparedState? _loaded;
    private volatile bool _running;

    // Read Loaded after this is false.
    public bool Running => _running;

    public PreparedState? Loaded => _loaded;

    // prepare runs on a worker and returns the load for the render thread. Failures from either are reported.
    public void Start(PreparedState state, Func<CancellationToken, Action> prepare, Action<Exception> failed)
    {
        CancellationToken cancel = _cancel.Token;
        _running = true;
        _last = _last.ContinueWith(_ =>
        {
            try
            {
                cancel.ThrowIfCancellationRequested();
                Action load = prepare(cancel);
                onRenderer(() => Load(state, load, cancel, failed));
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                End(cancel, () => failed(e));
            }
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    private void Load(PreparedState state, Action load, CancellationToken cancel, Action<Exception> failed)
    {
        if (cancel.IsCancellationRequested) return;
        try
        {
            load();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            End(cancel, () => failed(e));
            return;
        }

        End(cancel, () => _loaded = state);
    }

    // Ignored if cancelled.
    private void End(CancellationToken cancel, Action outcome)
    {
        lock (_gate)
        {
            if (cancel.IsCancellationRequested) return;
            outcome();
            _running = false;
        }
    }

    public void Forget()
    {
        lock (_gate)
        {
            _cancel.Cancel();
            _cancel = new CancellationTokenSource();
            _loaded = null;
            _running = false;
        }
    }

    public bool Wait(TimeSpan limit) => _last.Wait(limit);
}
