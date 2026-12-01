using System.Collections.Concurrent;

namespace BfresStudio.Shaded.King;

/// <summary>A hold on the name a model is prepared under, so only one session prepares it at a time.</summary>
/// <remarks>The viewport and the Add Material window prepare on their own, and two preparers writing one name's files make one of them fail. Whoever waited finds the files made.</remarks>
internal sealed class PreparationTurn : IDisposable
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Names = new(StringComparer.OrdinalIgnoreCase);

    private SemaphoreSlim? _held;

    private PreparationTurn(SemaphoreSlim held) => _held = held;

    // Waits until nothing else holds the name.
    public static PreparationTurn Wait(string name, CancellationToken cancel)
    {
        SemaphoreSlim turn = Names.GetOrAdd(name, _ => new SemaphoreSlim(1, 1));
        turn.Wait(cancel);
        return new PreparationTurn(turn);
    }

    public void Dispose() => Interlocked.Exchange(ref _held, null)?.Release();
}
