namespace BfresStudio.Core.Tests;

public sealed class UpdateStateTests : IDisposable
{
    private static readonly UpdateInfo Offered = new(new Version(2, 0, 0, 0), "", "https://example.com/release", "https://example.com/update.zip");

    private readonly string _folder = Directory.CreateTempSubdirectory("bfs-updates-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void OnlyACopyThatCanBeReplacedAsksToInstall()
    {
        StudioState state = new();
        int asked = 0;
        state.Updates.InstallRequested += _ => asked++;
        state.Updates.Present(Offered, false);
        state.Updates.Install();
        state.Updates.Present(Offered with { DownloadUrl = null }, true);
        state.Updates.Install();
        Assert.Equal(0, asked);
        state.Updates.Present(Offered, true);
        state.Updates.Install();
        state.Updates.Install();
        Assert.Equal(1, asked);
        Assert.Equal(0f, state.Updates.Downloaded);
    }

    [Fact]
    public void AFailedDownloadLeavesTheOfferAndAFinishedOneTakesIt()
    {
        StudioState state = new();
        state.Updates.Present(Offered, true);
        state.Updates.Install();
        state.Updates.Progress(2f);
        Assert.Equal(1f, state.Updates.Downloaded);
        state.Updates.DownloadEnded(false);
        Assert.Equal(Offered, state.Updates.Offer);
        Assert.Null(state.Updates.Downloaded);
        state.Updates.Progress(0.5f);
        Assert.Null(state.Updates.Downloaded);
        state.Updates.Install();
        state.Updates.DownloadEnded(true);
        Assert.Null(state.Updates.Offer);
    }

    [Fact]
    public void ASkippedVersionIsRememberedAndLaterIsNot()
    {
        StudioState state = new();
        state.Updates.Present(Offered, true);
        state.Updates.Later();
        Assert.Null(state.Settings.Updates.Skipped);
        state.Updates.Present(Offered, true);
        state.Updates.Skip();
        Assert.Equal("2.0.0", state.Settings.Updates.Skipped);
        Assert.Null(state.Updates.Offer);
    }

    [Fact]
    public void ACheckIsNotAskedForWhileOneRuns()
    {
        StudioState state = new();
        int asked = 0;
        state.Updates.CheckRequested += () => asked++;
        state.Updates.RequestCheck();
        state.Updates.Checking = true;
        state.Updates.RequestCheck();
        Assert.Equal(1, asked);
    }

    [Fact]
    public void WhatIsRememberedIsSavedAsItChangesAndLoadedAgain()
    {
        string file = Path.Combine(_folder, "settings.json");
        StudioSettings saved = new();
        int changes = 0;
        saved.Changed += () => changes++;
        DateTime looked = new(2026, 5, 4, 3, 2, 1, DateTimeKind.Utc);
        saved.Updates.CheckAtStart = false;
        saved.Updates.LastChecked = looked;
        saved.Updates.Skipped = "2.0.0";
        saved.Updates.Seen = "1.0.0";
        saved.Updates.Seen = "1.0.0";
        Assert.Equal(4, changes);
        Assert.True(SettingsStore.Save(saved, file));
        StudioSettings loaded = new();
        Assert.True(loaded.Updates.CheckAtStart);
        SettingsStore.Load(loaded, file);
        Assert.False(loaded.Updates.CheckAtStart);
        Assert.Equal(looked, loaded.Updates.LastChecked);
        Assert.Equal(("2.0.0", "1.0.0"), (loaded.Updates.Skipped, loaded.Updates.Seen));
    }
}
