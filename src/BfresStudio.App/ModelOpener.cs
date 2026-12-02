using BfresStudio.Import;
using BfresStudio.Rendering;

namespace BfresStudio;

/// <summary>Opens model files without holding up the frame loop: a file is read on a worker thread and its textures then go to the card over several frames.</summary>
/// <remarks>
/// <see cref="Start"/> begins a read and <see cref="Advance"/>, called each frame on the GL thread, finishes it or tells the user why not; the previous file stays up meanwhile. Starting another file
/// drops the one in flight. A file opens in a tab of its own, or brings the tab it is already in forward. A file of only animations leaves the model up and lists its clips.
/// </remarks>
internal sealed class ModelOpener(StudioState state, ViewportRenderer renderer, AnimationLoader animations)
{
    private (string Path, Task<ModelDocument> Read)? _opening;
    private readonly Queue<string> _queued = new();

    private bool HasModel => state.Document is { Models.Count: > 0 };

    public void Start(string path)
    {
        if (HasModel && AnimationIndexer.IsNamedForAnimations(path)) animations.Add(path);
        else if (state.Tabs.Find(path) is { } open) state.Show(open);
        else Read(path);
    }

    // Opens each in turn, as when the files of the last session come back.
    public void StartMany(IEnumerable<string> paths)
    {
        foreach (string path in paths) _queued.Enqueue(path);
    }

    private void Read(string path)
    {
        if (!File.Exists(path))
        {
            state.Settings.ForgetRecent(path);
            state.Message = $"{Path.GetFileName(path)} is not there any more.";
            return;
        }

        // Copied here, as the preferences can change while the worker reads.
        string[] romfs = [.. state.Settings.RomfsPaths];
        renderer.DropPrepared();
        _opening = (path, Task.Run(() => BfresImporter.Load(path, romfs)));
        state.Opening = Path.GetFileName(path);
        state.Message = null;
    }

    public void Advance()
    {
        if (_opening is null && state.Opening is null && _queued.TryDequeue(out string? next)) Start(next);
        if (_opening is not { } opening || !opening.Read.IsCompleted || state.Unsaved.Pending is not null) return;
        ModelDocument? document = null;
        Exception? failure = null;
        try { document = opening.Read.GetAwaiter().GetResult(); }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException) { failure = e; }
        if (document is not null && !renderer.Prepare(document)) return;
        (_opening, state.Opening) = (null, null);
        if (document is { Models.Count: 0, Animations.Count: > 0 })
        {
            // Animations alone stay listed once a model for them is opened; one that is up already stays up.
            state.Animations.Add(new AnimationFile(document.Path, document.Animations));
            state.Tab = InspectorTab.Animations;
            if (HasModel)
            {
                state.Message = $"Listed the animations of {Path.GetFileName(opening.Path)}.";
                return;
            }
        }

        if (document is not null)
        {
            state.Open(document);
            state.Settings.AddRecent(opening.Path);
        }

        if (failure is not null) state.Failed(failure);
        else state.Message = $"Opened {Path.GetFileName(opening.Path)}" + (GameFolders.Protecting(opening.Path, state.Settings.RomfsPaths) is null ? "" : ". Game file: saving asks for a mod folder.");
        // A game folder above the file is offered as a romfs path, even if the file didn't open.
        if (GameFolders.Find(opening.Path) is { } own) state.RomfsOffer.Offer(own);
    }
}
