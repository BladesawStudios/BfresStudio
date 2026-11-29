namespace BfresStudio;

/// <summary>One animation: a name, how long it runs and whether it starts over.</summary>
/// <remarks>
/// The clip runs from frame 0 to <see cref="FrameCount"/>. Each kind of animation is a record of its own that adds what it animates. It is plain data, and a change makes a new clip.
/// <see cref="Unread"/> counts the curves of the file's clip that are stored in a way the studio cannot read, which the clip therefore plays without.
/// </remarks>
public abstract record AnimationClip(string Name, int FrameCount, bool Loop)
{
    public int Unread { get; init; }

    public abstract ClipKind Kind { get; }

    // The names of the bones or materials the clip moves.
    public abstract IEnumerable<string> Targets { get; }

    // The frames anything in the clip is keyed at, each once and in order.
    public IReadOnlyList<float> KeyFrames => [.. Keyed().Distinct().Order()];

    protected abstract IEnumerable<float> Keyed();
}
