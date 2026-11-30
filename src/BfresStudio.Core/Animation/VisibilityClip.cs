namespace BfresStudio;

/// <summary>Whether the shapes hung from one bone are drawn over time.</summary>
/// <remarks>The bone is found in a skeleton by its name, and its shapes are drawn while the curve is on.</remarks>
public sealed record BoneVisibilityTrack(string Bone, Curve Visible);

/// <summary>An animation of what is seen of a model, bone by bone.</summary>
/// <remarks>A clip belongs to no one model. A bone speaks for the shapes that hang from it and not for those of the bones below it.</remarks>
public sealed record VisibilityClip(string Name, int FrameCount, bool Loop, IReadOnlyList<BoneVisibilityTrack> Tracks) : AnimationClip(Name, FrameCount, Loop)
{
    public override ClipKind Kind => ClipKind.BoneVisibility;

    public override IEnumerable<string> Targets => Tracks.Select(t => t.Bone);

    protected override IEnumerable<float> Keyed() => Tracks.SelectMany(t => t.Visible.Keys.Select(k => k.Frame));

    protected override IEnumerable<Curve> Held() => Tracks.Select(t => t.Visible);
}
