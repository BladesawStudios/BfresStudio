namespace BfresStudio.Shaded.King.Tests;

public sealed class ModelPreparationsTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    // The loads are kept to be run by the test, as a render thread would run them.
    private readonly List<Action> _posted = [];
    private readonly List<Exception> _failures = [];

    private ModelPreparations New() => new(_posted.Add);

    private static PreparedState State() => PreparedState.Of(new ModelDocument("m.bfres", "Switch", "10", [], [], [], null, []));

    private void RunPosted()
    {
        foreach (Action job in _posted.ToArray()) job();
        _posted.Clear();
    }

    [Fact]
    public void AModelCountsAsLoadedOnlyOnceItsLoadHasRun()
    {
        ModelPreparations preparations = New();
        PreparedState state = State();
        bool loaded = false;
        preparations.Start(state, _ => () => loaded = true, _failures.Add);
        Assert.True(preparations.Wait(Limit));
        Assert.True(preparations.Running);
        Assert.Null(preparations.Loaded);
        RunPosted();
        Assert.True(loaded);
        Assert.False(preparations.Running);
        Assert.Same(state, preparations.Loaded);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFailureLeavesTheModelLoadedBefore(bool whilePreparing)
    {
        ModelPreparations preparations = New();
        PreparedState first = State();
        preparations.Start(first, _ => () => { }, _failures.Add);
        preparations.Wait(Limit);
        RunPosted();
        preparations.Start(State(), _ => whilePreparing ? throw new InvalidDataException() : () => throw new InvalidDataException(), _failures.Add);
        preparations.Wait(Limit);
        RunPosted();
        Assert.IsType<InvalidDataException>(Assert.Single(_failures));
        Assert.False(preparations.Running);
        Assert.Same(first, preparations.Loaded);
    }

    [Fact]
    public void WhatIsForgottenIsNeitherLoadedNorReported()
    {
        ModelPreparations preparations = New();
        using ManualResetEventSlim started = new(), release = new();
        bool loaded = false, cancelled = false;
        preparations.Start(State(), cancel =>
        {
            started.Set();
            release.Wait(Limit);
            cancelled = cancel.IsCancellationRequested;
            return () => loaded = true;
        }, _failures.Add);
        Assert.True(started.Wait(Limit));
        preparations.Forget();
        release.Set();
        preparations.Wait(Limit);
        RunPosted();
        Assert.True(cancelled);
        Assert.False(loaded);
        Assert.False(preparations.Running);
        Assert.Null(preparations.Loaded);
        Assert.Empty(_failures);
    }

    [Fact]
    public void APreparationWaitsForTheOneBeforeIt()
    {
        ModelPreparations preparations = New();
        using ManualResetEventSlim started = new(), release = new();
        List<int> order = [];
        preparations.Start(State(), _ =>
        {
            started.Set();
            release.Wait(Limit);
            lock (order) order.Add(1);
            return () => { };
        }, _failures.Add);
        Assert.True(started.Wait(Limit));
        preparations.Forget();
        preparations.Start(State(), _ =>
        {
            lock (order) order.Add(2);
            return () => { };
        }, _failures.Add);
        release.Set();
        Assert.True(preparations.Wait(Limit));
        Assert.Equal([1, 2], order);
    }
}
