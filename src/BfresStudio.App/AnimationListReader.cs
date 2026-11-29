using BfresStudio.Import;

namespace BfresStudio;

/// <summary>Keeps the state's listing of animation files that of the open file's game and mod.</summary>
/// <remarks>
/// <see cref="Follow"/> is called when another file is open and starts a read only when its romfs or mod folder differs from the last one. On a worker thread, the listing saved last time is shown at once
/// and then brought up to date with the files as they are; <see cref="AnimationState.Status"/> says what is being done. A read that another has overtaken is stopped.
/// </remarks>
internal sealed class AnimationListReader(StudioState state)
{
    private (string? Romfs, string? Mod) _followed;
    private CancellationTokenSource? _reading;

    public void Follow()
    {
        if (state.Document is not { } document) return;
        (string? romfs, string? mod) wanted = (GameFolders.For(document, state.Settings.RomfsPaths), GameFolders.ModRoot(document.Path));
        if (wanted == _followed) return;
        _followed = wanted;
        _reading?.Cancel();
        _reading = null;
        state.Animations.Game = [];
        state.Animations.Status = null;
        if (wanted.romfs is not { } found) return;
        CancellationTokenSource reading = _reading = new CancellationTokenSource();
        state.Animations.Status = "Finding animations...";
        Task.Run(() => Read(found, wanted.mod, reading.Token));
    }

    private void Read(string romfs, string? mod, CancellationToken cancel)
    {
        try
        {
            IReadOnlyList<AnimationEntry> saved = AnimationIndexer.Saved(romfs);
            if (cancel.IsCancellationRequested) return;
            state.Animations.Game = saved;
            // The saved listing is already there to look through, so bringing it up to date says nothing.
            Action<string>? progress = saved.Count > 0 ? null : text => { if (!cancel.IsCancellationRequested) state.Animations.Status = text; };
            if (progress is null) state.Animations.Status = null;
            IReadOnlyList<AnimationEntry> listed = AnimationIndexer.Build(romfs, mod, saved, progress, cancel);
            if (cancel.IsCancellationRequested) return;
            state.Animations.Game = listed;
            state.Animations.Status = listed.Count == 0 ? "No animation files were found in this romfs." : null;
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            if (!cancel.IsCancellationRequested) state.Animations.Status = $"The game's animations could not be listed: {e.Message}";
        }
    }
}
