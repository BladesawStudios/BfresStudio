namespace BfresStudio;

/// <summary>Which clip is playing and where it has got to.</summary>
/// <remarks>
/// <see cref="Advance"/> is given the time that passed and moves <see cref="Frame"/> by it at the games' rate and the chosen speed. A looping clip wraps round and another stops at its end, from where
/// playing again starts over. With no clip there is no pose. It is read and written from the main thread.
/// </remarks>
public sealed class Playback
{
    public const float FramesPerSecond = 30f;

    public AnimationClip? Clip { get; private set; }

    public float Frame { get; private set; }

    public bool Playing { get; private set; }

    public bool Loop { get; set; }

    public float Speed { get; set; } = 1f;

    private float End => Clip?.FrameCount ?? 0;

    // A clip takes its own looping, and starts playing from the top.
    public void Play(AnimationClip clip)
    {
        Clip = clip;
        Frame = 0f;
        Loop = clip.Loop;
        Playing = clip.FrameCount > 0;
    }

    public void Close()
    {
        Clip = null;
        Frame = 0f;
        Playing = false;
    }

    public void Toggle()
    {
        if (Clip is null || End <= 0f) return;
        if (!Playing && !Loop && Frame >= End) Frame = 0f;
        Playing = !Playing;
    }

    public void Seek(float frame)
    {
        Playing = false;
        Frame = Math.Clamp(frame, 0f, End);
    }

    // To the next or the previous whole frame, going round at the ends.
    public void Step(int direction)
    {
        if (Clip is null) return;
        float next = direction > 0 ? MathF.Floor(Frame) + 1f : MathF.Ceiling(Frame) - 1f;
        Seek(next > End ? 0f : next < 0f ? End : next);
    }

    public void Advance(float seconds)
    {
        if (!Playing || End <= 0f) return;
        Frame += seconds * FramesPerSecond * Speed;
        if (Frame < End) return;
        if (Loop) Frame %= End;
        else
        {
            Frame = End;
            Playing = false;
        }
    }
}
