using System.Numerics;

namespace BfresStudio;

/// <summary>One number of a bone's local transform.</summary>
/// <remarks><see cref="RotationW"/> exists only on a bone whose rotation is a quaternion.</remarks>
public enum BoneChannel
{
    ScaleX,
    ScaleY,
    ScaleZ,
    PositionX,
    PositionY,
    PositionZ,
    RotationX,
    RotationY,
    RotationZ,
    RotationW,
}

/// <summary>The curve that drives one number of a bone's local transform.</summary>
/// <remarks>A channel without a curve keeps its track's base value.</remarks>
public sealed record ChannelCurve(BoneChannel Channel, Curve Curve);

/// <summary>What a skeletal clip does to one bone, found in a skeleton by the bone's name.</summary>
/// <remarks>
/// <see cref="Scale"/>, <see cref="Rotation"/> and <see cref="Position"/> override the bone, and curves override single numbers. Rotation is a quaternion if <see cref="Quaternion"/> (driven whole by
/// <see cref="Turn"/>), else XYZ radians. <see cref="Compensate"/> overrides segment scale compensation.
/// </remarks>
public sealed record BoneTrack(string Bone, bool Quaternion, bool Compensate, Vector3? Scale, Vector4? Rotation, Vector3? Position, IReadOnlyList<ChannelCurve> Channels, RotationCurve? Turn = null);

/// <summary>An animation of a skeleton: a track for each bone it moves.</summary>
/// <remarks>A clip belongs to no one model. It plays on any skeleton that has bones of the names its tracks give, and leaves the others in their bind pose.</remarks>
public sealed record SkeletalClip(string Name, int FrameCount, bool Loop, IReadOnlyList<BoneTrack> Tracks) : AnimationClip(Name, FrameCount, Loop)
{
    public override ClipKind Kind => ClipKind.Skeletal;

    public override IEnumerable<string> Targets => Tracks.Select(t => t.Bone);

    protected override IEnumerable<float> Keyed() =>
        Tracks.SelectMany(t => t.Channels.SelectMany(c => c.Curve.Keys.Select(k => k.Frame)).Concat(t.Turn?.Keys.Select(k => k.Frame) ?? []));
}
