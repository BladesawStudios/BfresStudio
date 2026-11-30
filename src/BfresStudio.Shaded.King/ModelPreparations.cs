namespace BfresStudio.Shaded.King;

/// <summary>Prepares models away from the render thread, one at a time, and has each loaded on it.</summary>
/// <remarks>
/// <see cref="Loaded"/> says what the open model was prepared from. It changes only once a newer model is loaded, so the one before can be drawn until then, and a preparation or load that fails
/// leaves it as it was. <see cref="Forget"/> gives up what is under way along with what was loaded, for another file. A load runs on the thread <paramref name="onRenderer"/> posts to; the other
/// members are called from the window's thread.
/// </remarks>
internal sealed class ModelPreparations(Action<Action> onRenderer)
{
    private readonly Lock _gate = new();
    private CancellationTokenSource _cancel = new();
    private Task _last = Task.CompletedTask;
    private volatile PreparedState? _loaded;
    private volatile bool _running;

    // False only once Loaded holds what the latest preparation left, so read it first.
    public bool Running => _running;

    public PreparedState? Loaded => _loaded;

    // The preparation runs on a worker, after any before it, and returns the load to run on the render thread. A failure is reported from whichever of the two threads it happened on.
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

    // Records how a preparation ended, unless it has been given up since.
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

    // Waits for the worker to be done, whether its preparation was given up or not.
    public bool Wait(TimeSpan limit) => _last.Wait(limit);
}
