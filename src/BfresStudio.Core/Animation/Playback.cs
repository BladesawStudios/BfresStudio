namespace BfresStudio;

/// <summary>A clip that is playing, and where it came from when it was chosen from a list.</summary>
/// <remarks>It is one layer of a <see cref="Playback"/>.</remarks>
public sealed record PlayingClip(AnimationClip Clip, ClipReference? From = null);

/// <summary>Which clips are playing and where they have got to.</summary>
/// <remarks>
/// Clips play over one another as <see cref="Layers"/>, the last started on top. One of them, <see cref="Clip"/>, is the timeline's: the last started that has any length. <see cref="Advance"/> is given the
/// time that passed and the rate of the open model's game, <see cref="FramesPerSecond"/> unless it says otherwise, and moves <see cref="Frame"/> at that rate and the chosen speed over the clip's
/// <see cref="AnimationClip.Length"/>; a looping timeline wraps round and another stops at its end, from where playing again starts over. Where the length runs past the clip's last frame, <see cref="Frame"/> does too and the pose stays that of the last.
/// <see cref="Version"/> goes up whenever what is to be drawn may have changed. With no clip there is no pose. It is read and written from the main thread.
/// </remarks>
public sealed class Playback
{
    public const float FramesPerSecond = 30f;

    private readonly List<PlayingClip> _layers = [];
    // The frames played through since the clips were started, which each looping layer finds its own place in.
    private float _time;

    public IReadOnlyList<PlayingClip> Layers => _layers;

    public AnimationClip? Clip => (_layers.LastOrDefault(l => l.Clip.FrameCount > 0) ?? _layers.LastOrDefault())?.Clip;

    public float Frame { get; private set; }

    public bool Playing { get; private set; }

    public bool Loop { get; set; }

    public float Speed { get; set; } = 1f;

    public int Version { get; private set; }

    private float End => Clip?.Length ?? 0;

    // A clip takes the place of those of its kind, or joins them where add says so; a skeleton has room for one clip only. Everything starts from the top.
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

    // Each layer with the frame it is at. A layer other than the timeline's loops by its own length if it loops, and otherwise follows the timeline as far as its end.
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

    // To the next or the previous whole frame of the clip, going round at its ends.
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
