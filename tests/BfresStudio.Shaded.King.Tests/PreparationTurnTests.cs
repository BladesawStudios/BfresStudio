namespace BfresStudio.Shaded.King.Tests;

public sealed class PreparationTurnTests
{
    private static string Name() => Guid.NewGuid().ToString("N");

    [Fact]
    public async Task ANameIsHeldByOneAtATime()
    {
        string name = Name();
        PreparationTurn first = PreparationTurn.Wait(name, default);
        Task<PreparationTurn> second = Task.Run(() => PreparationTurn.Wait(name, default));
        Assert.False(await Task.WhenAny(second, Task.Delay(100)) == second);
        first.Dispose();
        (await second.WaitAsync(TimeSpan.FromSeconds(10))).Dispose();
    }

    [Fact]
    public void AnotherNameNeedNotWait()
    {
        using PreparationTurn first = PreparationTurn.Wait(Name(), default);
        using PreparationTurn other = PreparationTurn.Wait(Name(), new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token);
    }

    [Fact]
    public void ACancelledWaitHoldsNothing()
    {
        string name = Name();
        PreparationTurn first = PreparationTurn.Wait(name, default);
        Assert.Throws<OperationCanceledException>(() => PreparationTurn.Wait(name, new CancellationToken(true)));
        first.Dispose();
        first.Dispose();
        using PreparationTurn next = PreparationTurn.Wait(name, new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token);
    }
}
