using System.Numerics;

namespace BfresStudio;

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
            locals[i] = tracks.TryGetValue(bone.Name, out BoneTrack? track) ? Sample(bone, track, frame) : BoneLocal.Of(bone);
        }

        return BoneMath.World(locals, model.Scaling);
    }

    private static BoneLocal Sample(BoneData bone, BoneTrack track, float frame)
    {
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
        return new BoneLocal(bone.Parent, scale, turned.Matrix, position, track.Compensate);
    }
}
