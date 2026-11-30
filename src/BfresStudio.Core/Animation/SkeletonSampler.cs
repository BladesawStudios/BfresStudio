using System.Numerics;

namespace BfresStudio;

/// <summary>One bone's own scale, turn and place within its parent.</summary>
/// <remarks><see cref="Compensate"/> is the bone's segment scale compensation.</remarks>
public readonly record struct BonePose(Vector3 Scale, BoneRotation Rotation, Vector3 Position, bool Compensate);

/// <summary>Where a skeleton's bones are at a frame of a clip.</summary>
/// <remarks>
/// A bone the clip has a track for takes the track's base values, or its own where the track gives none (its rotation turned into the track's form), and then the curves' values at the frame. Every other
/// bone stays as it is in the bind pose.
/// </remarks>
public static class SkeletonSampler
{
    // Every bone's matrix in model space, in the skeleton's order.
    public static Matrix4x4[] World(ModelData model, SkeletalClip clip, float frame)
    {
        Dictionary<string, BoneTrack> tracks = new(clip.Tracks.Count, StringComparer.Ordinal);
        foreach (BoneTrack track in clip.Tracks) tracks[track.Bone] = track;
        BoneLocal[] locals = new BoneLocal[model.Skeleton.Count];
        for (int i = 0; i < locals.Length; i++)
        {
            BoneData bone = model.Skeleton[i];
            BonePose pose = Pose(bone, tracks.GetValueOrDefault(bone.Name), frame);
            locals[i] = new BoneLocal(bone.Parent, pose.Scale, pose.Rotation.Matrix, pose.Position, pose.Compensate);
        }

        return BoneMath.World(locals, model.Scaling);
    }

    // A bone's own transform at a frame: the bind pose's without a track.
    public static BonePose Pose(BoneData bone, BoneTrack? track, float frame)
    {
        if (track is null) return new BonePose(bone.Scale, bone.Rotation, bone.Position, bone.Compensate);
        Vector3 scale = track.Scale ?? bone.Scale, position = track.Position ?? bone.Position;
        Vector4 rotation = track.Rotation ?? bone.Rotation.As(track.Quaternion).Value;
        foreach (ChannelCurve channel in track.Channels)
        {
            float value = channel.Curve.At(frame);
            switch (channel.Channel)
            {
                case BoneChannel.ScaleX: scale.X = value; break;
                case BoneChannel.ScaleY: scale.Y = value; break;
                case BoneChannel.ScaleZ: scale.Z = value; break;
                case BoneChannel.PositionX: position.X = value; break;
                case BoneChannel.PositionY: position.Y = value; break;
                case BoneChannel.PositionZ: position.Z = value; break;
                case BoneChannel.RotationX: rotation.X = value; break;
                case BoneChannel.RotationY: rotation.Y = value; break;
                case BoneChannel.RotationZ: rotation.Z = value; break;
                default: rotation.W = value; break;
            }
        }

        BoneRotation turned = track.Turn is { } turn ? BoneRotation.Of(turn.At(frame)) : new BoneRotation(rotation, track.Quaternion);
        return new BonePose(scale, turned, position, track.Compensate);
    }
}
