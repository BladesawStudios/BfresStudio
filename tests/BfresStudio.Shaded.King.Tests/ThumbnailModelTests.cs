using System.Collections.Concurrent;

namespace BfresStudio.Shaded.King.Tests;

public sealed class ThumbnailModelTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    // The loads are kept to be run by the test, as the thumbnails' thread would run them.
    private readonly BlockingCollection<Action> _posted = [];

    private readonly List<Exception> _failures = [];

    private ThumbnailModel New() => new(() => throw new InvalidOperationException("No thread is needed."), _failures.Add, _posted.Add);

    private static ModelDocument Document(double rough)
    {
        MaterialData material = new("mat", "a", "s", [], [], 1, 0, Parameters: [new MaterialSetting("rough", MaterialSettingKind.Float, [rough], [])]);
        return new ModelDocument("m.bfres", "Switch", "10", [new ModelData("m", [], [material])], [], [], null, []);
    }

    private void RunPosted()
    {
        Assert.True(_posted.TryTake(out Action? load, Limit));
        load();
    }

    [Fact]
    public void TheOfferedCopyIsLoadedOnlyForTheModelShown()
    {
        ThumbnailModel thumbnails = New();
        PreparedState state = PreparedState.Of(Document(1));
        int loads = 0;
        thumbnails.Offer(state, _ => loads++);
        thumbnails.Follow(null);
        thumbnails.Follow(PreparedState.Of(Document(1) with { Path = "other.bfres" }));
        Assert.False(thumbnails.Loading);
        thumbnails.Follow(state);
        thumbnails.Follow(state);
        Assert.True(thumbnails.Loading);
        Assert.False(thumbnails.Has("m", "mat"));
        RunPosted();
        Assert.Equal(1, loads);
        Assert.False(thumbnails.Loading);
        Assert.True(thumbnails.Has("m", "mat"));
        Assert.Same(state, thumbnails.Loaded);
    }

    [Fact]
    public void ParametersChangedSinceTheCopyWasPreparedAreWritten()
    {
        ThumbnailModel thumbnails = New();
        PreparedState state = PreparedState.Of(Document(1));
        thumbnails.Offer(state, _ => { });
        thumbnails.Follow(state);
        RunPosted();
        Assert.Null(thumbnails.Changes(Document(1), 0));
        Assert.Equal("rough", Assert.Single(thumbnails.Changes(Document(2), 0)!.Values).Param);
        Assert.Same(state, thumbnails.Stamp(Document(2), 0, 0).Model);
    }

    [Fact]
    public void ACopyThatCannotBeLoadedIsReported()
    {
        ThumbnailModel thumbnails = New();
        PreparedState state = PreparedState.Of(Document(1));
        InvalidOperationException broken = new("The shaders did not compile.");
        thumbnails.Offer(state, _ => throw broken);
        thumbnails.Follow(state);
        RunPosted();
        Assert.Same(broken, Assert.Single(_failures));
        Assert.Null(thumbnails.Loaded);
    }

    [Fact]
    public void WhatIsForgottenIsNotLoaded()
    {
        ThumbnailModel thumbnails = New();
        PreparedState state = PreparedState.Of(Document(1));
        thumbnails.Offer(state, _ => { });
        thumbnails.Forget();
        thumbnails.Follow(state);
        Assert.False(thumbnails.Loading);
        Assert.Null(thumbnails.Loaded);
    }
}
