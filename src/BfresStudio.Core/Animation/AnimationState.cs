namespace BfresStudio;

/// <summary>A clip as it is listed: the file it is in, its name there and its kind.</summary>
/// <remarks>It names a clip before the file has been read. The kind tells apart clips of different families that share a name.</remarks>
public readonly record struct ClipReference(string File, string Clip, ClipKind Kind = ClipKind.Skeletal)
{
    public bool Names(AnimationClip clip) => clip.Name == Clip && clip.Kind.Family() == Kind.Family();
}

/// <summary>The animations at hand for the open model and those that are playing.</summary>
/// <remarks>
/// Clips come from the open file, user-opened files and the game. <see cref="ClipRequested"/> asks the app to play one, and <see cref="Version"/> rises when the list changes. Only the game listing,
/// actors and status may be set off the main thread.
/// </remarks>
public sealed class AnimationState
{
    private readonly List<AnimationEntry> _opened = [];
    private volatile IReadOnlyList<AnimationEntry> _game = [];
    private volatile IReadOnlyList<ActorEntry> _actors = [];
    private (ModelDocument Document, int Version)? _posedFor;
    private PosedFrame? _posed;
    private int _version;

    public Playback Playback { get; } = new();

    public AnimationExchange Exchange { get; } = new();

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

    public IReadOnlyList<ActorEntry> Actors
    {
        get => _actors;
        set
        {
            _actors = value;
            Interlocked.Increment(ref _version);
        }
    }

    public int Version => _version;

    // Null when idle.
    public string? Status { get; set; }

    // The flag adds the clip to those playing.
    public event Action<ClipReference, bool>? ClipRequested;

    public event Action? OpenFileRequested;

    public void RequestClip(ClipReference clip, bool add = false)
    {
        Chosen = clip;
        ClipRequested?.Invoke(clip, add);
    }

    public bool IsChosen(ClipReference clip) => Chosen == clip || Playback.Layers.Any(l => l.From == clip);

    public void Remove(PlayingClip layer)
    {
        Playback.Remove(layer);
        if (Playback.Layers.Count == 0) Close();
        else if (Chosen == layer.From) Chosen = null;
    }

    public void RequestOpenFile() => OpenFileRequested?.Invoke();

    // Stops the open file's clips that an edit removed or replaced.
    public void Follow(ModelDocument previous, ModelDocument next)
    {
        static bool Holds(ModelDocument document, AnimationClip clip) => document.Animations?.Any(c => ReferenceEquals(c, clip)) == true;
        foreach (PlayingClip layer in Playback.Layers.Where(l => Holds(previous, l.Clip) && !Holds(next, l.Clip)).ToList()) Remove(layer);
    }

    // The open file's clips first, then opened files, then the game's.
    public IEnumerable<AnimationEntry> Listed(ModelDocument document)
    {
        IEnumerable<AnimationEntry> own = document.Animations is { Count: > 0 } clips ? [AnimationEntry.Of(document.Path, clips)] : [];
        return own.Concat(_opened).Concat(_game).DistinctBy(e => e.Path, StringComparer.OrdinalIgnoreCase);
    }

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

    // Null when nothing changes the pose. The same object comes back until something does.
    public PosedFrame? Pose(ModelDocument? document)
    {
        if (document is null || Playback.Clip is null) return null;
        if (_posedFor is { } for_ && ReferenceEquals(for_.Document, document) && for_.Version == Playback.Version) return _posed;
        _posedFor = (document, Playback.Version);
        return _posed = PosedFrame.Of(document, Playback.Sample());
    }
}
