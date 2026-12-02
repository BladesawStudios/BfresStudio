namespace BfresStudio;

/// <summary>Downloads the release the user chose to install, then ends the studio so that it can be put in place.</summary>
/// <remarks>Unsaved changes are asked about before the studio ends. Until the downloaded copy has started, the installed one is as it was.</remarks>
internal sealed class UpdateInstalling
{
    private readonly StudioState _state;
    private readonly UpdateDownloader _downloader;
    private readonly Action _exit;
    private readonly Awaited _download = new();
    private readonly Latest _progress = new();
    private CancellationTokenSource? _cancel;

    public UpdateInstalling(StudioState state, HttpClient http, Action exit)
    {
        (_state, _downloader, _exit) = (state, new UpdateDownloader(http, InstallFolder.Staging), exit);
        state.Updates.InstallRequested += Fetch;
        state.Updates.CancelRequested += () => _cancel?.Cancel();
    }

    public void Advance()
    {
        _state.Updates.Progress(_progress.Value);
        _download.Advance();
    }

    private void Fetch(UpdateInfo update)
    {
        CancellationTokenSource cancel = new();
        _cancel = cancel;
        _progress.Value = 0f;
        _download.Start(Task.Run(() => _downloader.FetchAsync(update, _progress, cancel.Token)), Arrived, e => Failed(e, cancel.IsCancellationRequested));
    }

    private void Arrived(string build)
    {
        _state.Updates.DownloadEnded(true);
        _state.Unsaved.GuardAll(() => Replace(build));
    }

    private void Replace(string build)
    {
        if (UpdateHandOver.Start(build)) _exit();
        else _state.Message = "The update could not be started. Download it from the release's page instead.";
    }

    private void Failed(Exception error, bool cancelled)
    {
        _state.Updates.DownloadEnded(false);
        UpdateDownloader.Discard(InstallFolder.Staging);
        _state.Message = cancelled ? "The update download was cancelled." : $"The update could not be downloaded: {error.Message}";
    }

    // How far the download has come, written by the thread doing it and read each frame.
    private sealed class Latest : IProgress<float>
    {
        public volatile float Value;

        public void Report(float value) => Value = value;
    }
}
