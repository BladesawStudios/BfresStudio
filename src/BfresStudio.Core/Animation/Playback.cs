namespace BfresStudio;

/// <summary>A clip that is playing, and where it came from when it was chosen from a list.</summary>
/// <remarks>It is one layer of a <see cref="Playback"/>.</remarks>
public sealed record PlayingClip(AnimationClip Clip, ClipReference? From = null);

/// <summary>Which clips are playing and where they have got to.</summary>
/// <remarks>
/// Clips layer in start order (<see cref="Layers"/>), the latest on top. <see cref="Clip"/>, the latest with any length, drives the timeline, looping or stopping at its end. <see cref="Advance"/>
/// moves <see cref="Frame"/> at the game's rate times the chosen speed; past a clip's last frame the last pose holds. <see cref="Version"/> rises when the picture may change. Main thread only.
/// </remarks>
public sealed class Playback
{
    public const float FramesPerSecond = 30f;

    private readonly List<PlayingClip> _layers = [];
    // Frames played since the clips started. Each looping layer wraps it by its own length.
    private float _time;

    public IReadOnlyList<PlayingClip> Layers => _layers;

    public AnimationClip? Clip => (_layers.LastOrDefault(l => l.Clip.FrameCount > 0) ?? _layers.LastOrDefault())?.Clip;

    public float Frame { get; private set; }

    public bool Playing { get; private set; }

    public bool Loop { get; set; }

    public float Speed { get; set; } = 1f;

    public int Version { get; private set; }

    private float End => Clip?.Length ?? 0;

    // Replaces the clips of its kind unless added; only one skeletal clip plays at a time. Restarts everything.
    public void Play(AnimationClip clip, ClipReference? from = null, bool add = false)
    {
        _layers.RemoveAll(l => ReferenceEquals(l.Clip, clip) || (l.Clip.Kind == clip.Kind && (!add || clip.Kind == ClipKind.Skeletal)));
        _layers.Add(new PlayingClip(clip, from));
        (Frame, _time) = (0f, 0f);
        Loop = Clip!.Loop;
        Playing = Clip.FrameCount > 0;
        Version++;
    }

    public void Remove(PlayingClip layer)
    {
        AnimationClip? timeline = Clip;
        if (!_layers.Remove(layer)) return;
        if (_layers.Count == 0)
        {
            Close();
            return;
        }

        if (!ReferenceEquals(timeline, Clip)) Loop = Clip!.Loop;
        Frame = Math.Min(Frame, End);
        if (End <= 0f) Playing = false;
        Version++;
    }

    public void Close()
    {
        _layers.Clear();
        (Frame, _time) = (0f, 0f);
        Playing = false;
        Version++;
    }

    // Layers besides the timeline's loop by their own length, or follow the timeline to their end.
    public IReadOnlyList<(AnimationClip Clip, float Frame)> Sample()
    {
        AnimationClip? timeline = Clip;
        return [.. _layers.Select(l => (l.Clip, Math.Min(
            !ReferenceEquals(l.Clip, timeline) && l.Clip is { Loop: true, FrameCount: > 0 } looping ? _time % looping.Length : Frame, l.Clip.FrameCount)))];
    }

    public void Toggle()
    {
        if (Clip is null || End <= 0f) return;
        if (!Playing && !Loop && Frame >= End) Seek(0f);
        Playing = !Playing;
    }

    public void Seek(float frame)
    {
        Playing = false;
        Frame = _time = Math.Clamp(frame, 0f, End);
        Version++;
    }

    // Wraps at the ends.
    public void Step(int direction)
    {
        if (Clip is not { FrameCount: var last }) return;
        float at = Math.Min(Frame, last), next = direction > 0 ? MathF.Floor(at) + 1f : MathF.Ceiling(at) - 1f;
        Seek(next > last ? 0f : next < 0f ? last : next);
    }

    public void Advance(float seconds, float framesPerSecond = FramesPerSecond)
    {
        if (!Playing || End <= 0f) return;
        float passed = seconds * framesPerSecond * Speed;
        Frame += passed;
        _time += passed;
        Version++;
        if (Frame < End) return;
        if (Loop) Frame %= End;
        else
        {
            _time -= Frame - End;
            Frame = End;
            Playing = false;
        }
    }
}
