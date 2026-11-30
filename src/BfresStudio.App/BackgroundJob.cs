namespace BfresStudio;

/// <summary>Does one piece of work on files at a time on a worker thread, and what follows from it on the main thread.</summary>
/// <remarks>
/// <see cref="Advance"/>, called once a frame on the main thread, runs what a finished piece of work hands back, unless another model was opened meanwhile. Work that fails over a file is said to the
/// user; any other error is thrown from there.
/// </remarks>
internal sealed class BackgroundJob(StudioState state)
{
    private (string? Model, Task<Action> Work)? _running;

    public void Start(string saying, Func<Action> work)
    {
        if (_running is not null)
        {
            state.Message = "Wait for the animations still being read or written.";
            return;
        }

        _running = (state.Document?.Path, Task.Run(work));
        state.Message = saying;
    }

    public void Advance()
    {
        if (_running is not { } running || !running.Work.IsCompleted) return;
        _running = null;
        try
        {
            Action then = running.Work.GetAwaiter().GetResult();
            if (state.Document?.Path == running.Model) then();
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            state.Message = e.Message;
        }
    }
}
