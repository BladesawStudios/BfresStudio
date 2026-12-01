using BfresStudio.Import;

namespace BfresStudio;

/// <summary>Reads animation files on a worker thread and plays the clips that were chosen from them, or lists the clips of a file the user opened.</summary>
/// <remarks>
/// <see cref="Advance"/>, once a frame, hands over read clips in the order chosen. Recent files are cached per model. A replacing choice drops pending ones, and unreadable files are reported.
/// </remarks>
internal sealed class AnimationLoader(StudioState state)
{
    private const int Kept = 4;

    private readonly List<(string? Model, AnimationFile File)> _files = [];
    private readonly List<(string? Model, Task<AnimationFile> Read, Action? Then)> _adding = [];
    private readonly List<(ClipReference Clip, bool Add, string? Model, Task<AnimationFile> Read)> _wanted = [];
    private string? _saidBefore;

    public void Play(ClipReference clip, bool add)
    {
        if (!add) _wanted.Clear();
        Task<AnimationFile> read = Fetch(clip.File);
        _wanted.Add((clip, add, state.Document?.Path, read));
        if (!read.IsCompleted) state.Message = $"Reading {Path.GetFileName(clip.File)}...";
        _saidBefore = state.Message;
    }

    // For a file the user opened or one just written. Anything kept of it is read again.
    public void Add(string path, Action? then = null)
    {
        _files.RemoveAll(f => f.File.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
        _adding.Add((state.Document?.Path, Read(path), then));
    }

    public void Advance()
    {
        while (_wanted.Count > 0 && _wanted[0].Read.IsCompleted)
        {
            var (clip, add, model, read) = _wanted[0];
            _wanted.RemoveAt(0);
            // The choice may have been taken back while this was read.
            if (state.Animations.Chosen is null || state.Document?.Path != model || Take(model, read) is not { } file) continue;
            if (state.Message == _saidBefore) state.Message = null;
            if (file.Clips.FirstOrDefault(clip.Names) is { } found) state.Animations.Playback.Play(found, clip, add);
            else state.Message = $"{Path.GetFileName(file.Path)} no longer holds {clip.Clip}.";
        }

        foreach (var adding in _adding.Where(a => a.Read.IsCompleted).ToList())
        {
            _adding.Remove(adding);
            if (Take(adding.Model, adding.Read) is not { } file) continue;
            if (file.Clips.Count == 0)
            {
                state.Message = $"{Path.GetFileName(file.Path)} holds no animations.";
                continue;
            }

            state.Animations.Add(file);
            state.Tab = InspectorTab.Animations;
            state.Message = $"Listed {file.Clips.Count} animation{(file.Clips.Count == 1 ? "" : "s")} from {Path.GetFileName(file.Path)}.";
            adding.Then?.Invoke();
        }
    }

    // The open file's clips are already read, and a recent file's are kept.
    private Task<AnimationFile> Fetch(string path)
    {
        if (state.Document is { Animations: { } own } document && document.Path.Equals(path, StringComparison.OrdinalIgnoreCase)) return Task.FromResult(new AnimationFile(document.Path, own));
        AnimationFile? kept = _files.FirstOrDefault(f => f.Model == state.Document?.Path && f.File.Path.Equals(path, StringComparison.OrdinalIgnoreCase)).File;
        return kept is null ? Read(path) : Task.FromResult(kept);
    }

    private Task<AnimationFile> Read(string path)
    {
        // Copied here, as both can change while the worker reads.
        string[] romfs = [.. state.Settings.RomfsPaths];
        ModelDocument? model = state.Document;
        return Task.Run(() => AnimationReader.Read(path, romfs, model));
    }

    private AnimationFile? Take(string? model, Task<AnimationFile> read)
    {
        try
        {
            AnimationFile file = read.GetAwaiter().GetResult();
            if (file.Path.Equals(model, StringComparison.OrdinalIgnoreCase)) return file;
            _files.RemoveAll(f => f.File.Path.Equals(file.Path, StringComparison.OrdinalIgnoreCase));
            _files.Insert(0, (model, file));
            if (_files.Count > Kept) _files.RemoveAt(Kept);
            return file;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            state.Message = e.Message;
            return null;
        }
    }
}
