using BfresStudio.Import;
using BfresStudio.Rendering;

namespace BfresStudio;

/// <summary>Opens model files without holding up the frame loop: a file is read on a worker thread and its textures then go to the card over several frames.</summary>
/// <remarks>
/// <see cref="Start"/> begins a read, and <see cref="Advance"/>, called once a frame on the thread that owns the state and the GL context, carries it on until the document is opened or the user is
/// told why it could not be. Until then <see cref="StudioState.Opening"/> names the file and the one that was open stays on screen. Starting another file drops the one in flight. An error that is
/// not about the file is thrown from <see cref="Advance"/>. When the open file has unsaved changes <see cref="Start"/> asks about them first, and no file arrives while that question is open. A file of
/// animations opened while there is a model leaves the model up and has its clips listed.
/// </remarks>
internal sealed class ModelOpener(StudioState state, ViewportRenderer renderer, AnimationLoader animations)
{
    private (string Path, Task<ModelDocument> Read)? _opening;

    private bool HasModel => state.Document is { Models.Count: > 0 };

    public void Start(string path)
    {
        if (HasModel && AnimationIndexer.IsNamedForAnimations(path)) animations.Add(path);
        else state.GuardUnsaved(() => Read(path));
    }

    private void Read(string path)
    {
        // The romfs paths are copied here: the preferences can change while the worker reads.
        string[] romfs = [.. state.Settings.RomfsPaths];
        renderer.DropPrepared();
        _opening = (path, Task.Run(() => BfresImporter.Load(path, romfs)));
        state.Opening = Path.GetFileName(path);
        state.Message = null;
    }

    public void Advance()
    {
        if (_opening is not { } opening || !opening.Read.IsCompleted || state.PendingAfterUnsaved is not null) return;
        ModelDocument? document = null;
        string? failure = null;
        try { document = opening.Read.GetAwaiter().GetResult(); }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException) { failure = e.Message; }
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

        if (document is not null) state.Open(document);
        state.Message = failure ?? $"Opened {Path.GetFileName(opening.Path)}" + (GameFolders.IsVanilla(opening.Path) ? ". This is a game file: it is never written, and saving asks for a mod folder." : "");
        // Whether or not the file opened, a game folder above it is offered as a romfs path the user may not have added yet.
        if (GameFolders.Find(opening.Path) is { } own) state.OfferRomfsPath(own);
    }
}
