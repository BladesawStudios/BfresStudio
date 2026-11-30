using System.Numerics;

namespace BfresStudio.Import;

/// <summary>Makes a skeletal clip of where a glTF animation puts a model's bones.</summary>
/// <remarks>
/// A bone gets a track where the animation takes it out of its bind pose, or where the clip being replaced had one. Its position, scale and rotation are each kept where they differ from the bind pose or
/// were kept before; a number that stays the same is a base value, and one that changes has a curve fitted to its frames. Differences too small to see, which storing floats leaves behind, count as none. A
/// bone the file moves just as that clip does keeps the clip's track.
/// </remarks>
internal static class GltfSkeletalReader
{
    private const float PositionTolerance = 2e-5f, ScaleTolerance = 5e-5f, AngleTolerance = 1e-4f, TurnTolerance = 5e-5f;

    // unchanged says of a bone whether the file moves it as the clip being replaced does.
    public static SkeletalClip? Read(GltfBoneMotion motion, ModelData model, SkeletalClip? like, string name, Func<int, bool> unchanged)
    {
        List<BoneTrack> tracks = [];
        int frames = 0;
        for (int b = 0; b < model.Skeleton.Count; b++)
        {
            if (motion.Frames[b] is not { } poses) continue;
            frames = poses.Length;
            BoneData bone = model.Skeleton[b];
            BoneTrack? before = like?.Tracks.FirstOrDefault(t => t.Bone == bone.Name);
            if ((unchanged(b) ? before : Track(bone, poses, before)) is { } track) tracks.Add(track);
        }

        // A track for a bone this model does not have stays as it was.
        if (like is not null)
            tracks.AddRange(like.Tracks.Where(t => model.Skeleton.All(b => b.Name != t.Bone) && (like.FrameCount == frames - 1 || t.Channels.All(c => c.Curve.Keys[^1].Frame <= frames - 1))));
        return tracks.Count == 0 ? null : new SkeletalClip(name, Math.Max(frames - 1, 0), like?.Loop ?? false, tracks);
    }

    private static BoneTrack? Track(BoneData bone, BonePose[] poses, BoneTrack? like)
    {
        bool quaternion = like?.Quaternion ?? bone.Rotation.IsQuaternion;
        List<ChannelCurve> channels = [];
        Vector4 rest = bone.Rotation.As(quaternion).Value;
        if (!quaternion) rest.W = 1f;
        float[][] scale = Numbers(poses.Select(p => new Vector4(p.Scale, 0f)), 3), position = Numbers(poses.Select(p => new Vector4(p.Position, 0f)), 3);
        float[][] rotation = Numbers(Rotations(poses, rest, quaternion), quaternion ? 4 : 3);
        bool scaled = Snap(scale, new Vector4(bone.Scale, 0f), ScaleTolerance), placed = Snap(position, new Vector4(bone.Position, 0f), PositionTolerance);
        float turnTolerance = quaternion ? TurnTolerance : AngleTolerance;
        bool turned = Snap(rotation, rest, turnTolerance);
        scaled |= like?.Scale is not null || Had(like, BoneChannel.ScaleX, BoneChannel.ScaleZ);
        placed |= like?.Position is not null || Had(like, BoneChannel.PositionX, BoneChannel.PositionZ);
        turned |= like?.Rotation is not null || like?.Turn is not null || Had(like, BoneChannel.RotationX, BoneChannel.RotationW);
        if (!scaled && !placed && !turned && like is null) return null;
        if (scaled) Curves(channels, scale, BoneChannel.ScaleX, ScaleTolerance, like);
        if (turned) Curves(channels, rotation, BoneChannel.RotationX, turnTolerance, like);
        if (placed) Curves(channels, position, BoneChannel.PositionX, PositionTolerance, like);
        Vector4? turn = turned ? new Vector4(rotation[0][0], rotation[1][0], rotation[2][0], quaternion ? rotation[3][0] : 1f) : null;
        return new BoneTrack(bone.Name, quaternion, poses[0].Compensate, scaled ? First(scale) : null, turn, placed ? First(position) : null, channels);
    }

    private static IEnumerable<Vector4> Rotations(BonePose[] poses, Vector4 rest, bool quaternion)
    {
        Quaternion turn = new(rest.X, rest.Y, rest.Z, rest.W);
        Vector3 angles = new(rest.X, rest.Y, rest.Z);
        foreach (BonePose pose in poses)
        {
            if (quaternion)
            {
                turn = RotationSeries.Near(pose.Rotation.Quaternion, turn);
                yield return new Vector4(turn.X, turn.Y, turn.Z, turn.W);
            }
            else
            {
                angles = RotationSeries.Near(pose.Rotation.Quaternion, angles);
                yield return new Vector4(angles, 0f);
            }
        }
    }

    // Each number's value at every frame.
    private static float[][] Numbers(IEnumerable<Vector4> frames, int width)
    {
        Vector4[] all = [.. frames];
        return [.. Enumerable.Range(0, width).Select(c => all.Select(v => v[c]).ToArray())];
    }

    // Puts every sample within the tolerance of the rest value on it exactly, and says whether any lies farther off.
    private static bool Snap(float[][] numbers, Vector4 rest, float tolerance)
    {
        bool moved = false;
        for (int c = 0; c < numbers.Length; c++)
            for (int f = 0; f < numbers[c].Length; f++)
                if (MathF.Abs(numbers[c][f] - rest[c]) <= tolerance) numbers[c][f] = rest[c];
                else moved = true;
        return moved;
    }

    private static Vector3 First(float[][] numbers) => new(numbers[0][0], numbers[1][0], numbers[2][0]);

    private static bool Had(BoneTrack? track, BoneChannel from, BoneChannel to) => track?.Channels.Any(c => c.Channel >= from && c.Channel <= to) == true;

    // The channels run in the order their numbers are given, from the first of them.
    private static void Curves(List<ChannelCurve> into, float[][] numbers, BoneChannel first, float tolerance, BoneTrack? like)
    {
        for (int c = 0; c < numbers.Length; c++)
        {
            if (CurveFit.IsConstant(numbers[c], tolerance)) continue;
            BoneChannel channel = first + c;
            bool stepped = like?.Channels.FirstOrDefault(x => x.Channel == channel)?.Curve.Shape == CurveShape.Step;
            into.Add(new ChannelCurve(channel, stepped ? CurveFit.Stepped(numbers[c]) : CurveFit.Smooth(numbers[c], tolerance)));
        }
    }
}
