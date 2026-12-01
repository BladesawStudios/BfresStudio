using System.Text.Json;

namespace BfresStudio;

/// <summary>Carries on, on the main thread, from work done elsewhere for the updater.</summary>
/// <remarks>
/// <see cref="Advance"/>, called once a frame, hands a finished piece of work's result on, or what went wrong with the network or the files. Any other error is thrown from there. Work started while another
/// is awaited takes its place.
/// </remarks>
internal sealed class Awaited
{
    private (Task Work, Action Then)? _running;

    public void Start<T>(Task<T> work, Action<T> done, Action<Exception> failed)
    {
        _running = (work, () =>
        {
            T result;
            try { result = work.GetAwaiter().GetResult(); }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or IOException or UnauthorizedAccessException or InvalidDataException)
            {
                failed(e);
                return;
            }

            done(result);
        });
    }

    public void Advance()
    {
        if (_running is not { Work.IsCompleted: true } running) return;
        _running = null;
        running.Then();
    }
}
