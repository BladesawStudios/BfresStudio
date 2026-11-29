namespace BfresStudio;

/// <summary>A clip as it is listed: the file it is in and its name there.</summary>
/// <remarks>It names a clip before the file has been read.</remarks>
public readonly record struct ClipReference(string File, string Clip);

/// <summary>The animations at hand for the open model and the one that is playing.</summary>
/// <remarks>
/// Clips are listed from three places: the open file itself, files the user opened for their animations, and the game's listing. Choosing one asks the app, through <see cref="ClipRequested"/>, to read
/// its file and play it. <see cref="Pose"/> is what the views draw. <see cref="Version"/> goes up whenever the list changes. The listing and its status may be set from a worker thread; the rest belongs
/// to the main thread.
/// </remarks>
public sealed class AnimationState
{
    private readonly List<AnimationEntry> _opened = [];
    private volatile IReadOnlyList<AnimationEntry> _game = [];
    private (ModelDocument Document, AnimationClip Clip, float Frame)? _posedFor;
    private PosedFrame? _posed;
    private int _version;

    public Playback Playback { get; } = new();

    // The clip chosen, which is the one playing or the one on its way.
    public ClipReference? Chosen { get; private set; }

    public IReadOnlyList<AnimationEntry> Game
    {
        get => _game;
        set
        {
            _game = value;
            Interlocked.Increment(ref _version);
        }
    }

    public int Version => _version;

    // What the game's listing is doing, or null.
    public string? Status { get; set; }

    public event Action<ClipReference>? ClipRequested;

    public event Action? OpenFileRequested;

    public void RequestClip(ClipReference clip)
    {
        Chosen = clip;
        ClipRequested?.Invoke(clip);
    }

    public void RequestOpenFile() => OpenFileRequested?.Invoke();

    // Every file to list, each once: the open file's own clips first, then the files opened, then the game's.
    public IEnumerable<AnimationEntry> Listed(ModelDocument document)
    {
        IEnumerable<AnimationEntry> own = document.Animations is { Count: > 0 } clips ? [AnimationEntry.Of(document.Path, clips)] : [];
        return own.Concat(_opened).Concat(_game).DistinctBy(e => e.Path, StringComparer.OrdinalIgnoreCase);
    }

    // True for a file the user opened for its animations.
    public bool Opened(string path) => _opened.Any(e => e.Path.Equals(path, StringComparison.OrdinalIgnoreCase));

    public void Add(AnimationFile file)
    {
        _opened.RemoveAll(e => e.Path.Equals(file.Path, StringComparison.OrdinalIgnoreCase));
        _opened.Insert(0, AnimationEntry.Of(file.Path, file.Clips));
        Interlocked.Increment(ref _version);
    }

    public void Close()
    {
        Playback.Close();
        Chosen = null;
        (_posedFor, _posed) = (null, null);
    }

    // The document's pose at the playing frame, or null when nothing moves it. The same object is given until something about it changes.
    public PosedFrame? Pose(ModelDocument? document)
    {
        if (document is null || Playback.Clip is not SkeletalClip clip) return null;
        if (_posedFor is { } for_ && ReferenceEquals(for_.Document, document) && ReferenceEquals(for_.Clip, clip) && for_.Frame == Playback.Frame) return _posed;
        _posedFor = (document, clip, Playback.Frame);
        return _posed = PosedFrame.Of(document, clip, Playback.Frame);
    }
}
