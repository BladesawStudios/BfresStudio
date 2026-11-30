namespace BfresStudio;

/// <summary>One animation: a name, how long it runs and whether it starts over.</summary>
/// <remarks>
/// The clip runs from frame 0 to <see cref="FrameCount"/>, and takes <see cref="Length"/> frames to play. Each kind of animation is a record of its own that adds what it animates. It is plain data, and a
/// change makes a new clip. <see cref="Unread"/> counts the curves of the file's clip that are stored in a way the studio cannot read, which the clip therefore plays without.
/// </remarks>
public abstract record AnimationClip(string Name, int FrameCount, bool Loop)
{
    public int Unread { get; init; }

    public abstract ClipKind Kind { get; }

    // One frame more than FrameCount where a held value is first reached at the last frame and so needs a frame of its own to be seen.
    public int Length => FrameCount > 0 && Held().Any(ChangesAtTheEnd) ? FrameCount + 1 : FrameCount;

    // Whether every curve of the clip holds its value from one key to the next, so that what a frame shows lasts until the next frame.
    public bool Stepped => Held().Any() && Held().All(c => c.Shape == CurveShape.Step);

    // The names of the bones or materials the clip moves.
    public abstract IEnumerable<string> Targets { get; }

    // The frames anything in the clip is keyed at, each once and in order.
    public IReadOnlyList<float> KeyFrames => [.. Keyed().Distinct().Order()];

    protected abstract IEnumerable<float> Keyed();

    // The curves of the clip that may hold one value until the next.
    protected virtual IEnumerable<Curve> Held() => [];

    // A looping clip that ends on the value it starts with shows it when it comes round.
    private bool ChangesAtTheEnd(Curve curve)
    {
        if (curve.Shape != CurveShape.Step) return false;
        float last = curve.At(FrameCount);
        return last != curve.At(FrameCount - 1) && (!Loop || last != curve.At(0f));
    }
}
