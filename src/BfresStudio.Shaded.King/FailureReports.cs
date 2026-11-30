namespace BfresStudio.Shaded.King;

/// <summary>The failure a renderer has to report, until the window's thread takes it.</summary>
/// <remarks>
/// <see cref="Report"/> is called from whichever thread failed. One waits at a time: a later failure takes its place, except that one which leaves nothing to show is not displaced by one which does
/// not, since it is what the view has to act on.
/// </remarks>
internal sealed class FailureReports
{
    private readonly Lock _gate = new();
    private ShadedFailure? _waiting;

    public void Report(Exception e, bool nothingToShow)
    {
        lock (_gate)
        {
            if (_waiting is { NothingToShow: true } && !nothingToShow) return;
            _waiting = ShadedFailure.Of(e, nothingToShow);
        }
    }

    // The failure waiting, once.
    public ShadedFailure? Take()
    {
        lock (_gate)
        {
            ShadedFailure? taken = _waiting;
            _waiting = null;
            return taken;
        }
    }

    public void Forget() => Take();
}
