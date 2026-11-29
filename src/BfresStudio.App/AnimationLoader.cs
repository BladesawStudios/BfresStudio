using BfresStudio.Import;

namespace BfresStudio;

/// <summary>Reads animation files on a worker thread and plays the clip that was chosen from one, or lists the clips of a file the user opened.</summary>
/// <remarks>
/// <see cref="Advance"/>, called once a frame on the main thread, hands over what has been read. The files read last are kept, so going through a file's clips reads it once. Choosing a clip while
/// another is on its way drops that one. A file that cannot be read is said to the user.
/// </remarks>
internal sealed class AnimationLoader(StudioState state)
{
    private const int Kept = 4;

    private readonly List<AnimationFile> _files = [];
    private readonly List<Task<AnimationFile>> _adding = [];
    private (ClipReference Clip, Task<AnimationFile> Read)? _wanted;

    public void Play(ClipReference clip)
    {
        _wanted = null;
        // The open file's own clips are read already.
        if (state.Document is { Animations: { } own } document && document.Path.Equals(clip.File, StringComparison.OrdinalIgnoreCase)) Start(new AnimationFile(document.Path, own), clip.Clip);
        else if (_files.FirstOrDefault(f => f.Path.Equals(clip.File, StringComparison.OrdinalIgnoreCase)) is { } kept) Start(kept, clip.Clip);
        else
        {
            _wanted = (clip, Read(clip.File));
            state.Message = $"Reading {Path.GetFileName(clip.File)}...";
        }
    }

    // A file the user opened for its animations.
    public void Add(string path) => _adding.Add(Read(path));

    public void Advance()
    {
        if (_wanted is { } wanted && wanted.Read.IsCompleted)
        {
            _wanted = null;
            // A choice taken back meanwhile, by another model being opened, plays nothing.
            if (Take(wanted.Read) is { } file && state.Animations.Chosen == wanted.Clip)
            {
                state.Message = null;
                Start(file, wanted.Clip.Clip);
            }
        }

        foreach (Task<AnimationFile> read in _adding.Where(t => t.IsCompleted).ToList())
        {
            _adding.Remove(read);
            if (Take(read) is not { } file) continue;
            if (file.Clips.Count == 0)
            {
                state.Message = $"{Path.GetFileName(file.Path)} holds no skeletal animations.";
                continue;
            }

            state.Animations.Add(file);
            state.Tab = InspectorTab.Animations;
            state.Message = $"Listed {file.Clips.Count} animation{(file.Clips.Count == 1 ? "" : "s")} from {Path.GetFileName(file.Path)}.";
        }
    }

    private Task<AnimationFile> Read(string path)
    {
        // The romfs paths are copied here: the preferences can change while the worker reads.
        string[] romfs = [.. state.Settings.RomfsPaths];
        return Task.Run(() => AnimationReader.Read(path, romfs));
    }

    private AnimationFile? Take(Task<AnimationFile> read)
    {
        try
        {
            AnimationFile file = read.GetAwaiter().GetResult();
            _files.RemoveAll(f => f.Path.Equals(file.Path, StringComparison.OrdinalIgnoreCase));
            _files.Insert(0, file);
            if (_files.Count > Kept) _files.RemoveAt(Kept);
            return file;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            state.Message = e.Message;
            return null;
        }
    }

    private void Start(AnimationFile file, string name)
    {
        if (file.Clips.FirstOrDefault(c => c.Name == name) is { } clip) state.Animations.Playback.Play(clip);
        else state.Message = $"{Path.GetFileName(file.Path)} no longer holds {name}.";
    }
}
