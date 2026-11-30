using System.Numerics;

namespace BfresStudio.Import;

/// <summary>Puts a bone track's rotation into the form a file can store it in.</summary>
/// <remarks>A track that changes form is sampled at every frame: as angles with curves fitted through them, or as quaternions with a key wherever turning evenly between its neighbours would not do.</remarks>
internal static class BoneTurns
{
    private const float AngleTolerance = 1e-4f, TurnTolerance = 5e-5f;

    private static bool IsTurn(ChannelCurve channel) => channel.Channel >= BoneChannel.RotationX;

    // The track with its rotation as angles about X, Y and Z.
    public static BoneTrack ToAngles(BoneTrack track, int frameCount)
    {
        if (!track.Quaternion && track.Turn is null) return track;
        ChannelCurve[] others = [.. track.Channels.Where(c => !IsTurn(c))];
        if (track.Rotation is null && track.Turn is null && others.Length == track.Channels.Count) return track with { Quaternion = false };
        Vector3[] angles = new Vector3[frameCount + 1];
        Vector3 before = Vector3.Zero;
        Quaternion[] turns = Sampled(track, frameCount);
        for (int f = 0; f <= frameCount; f++) angles[f] = before = RotationSeries.Near(turns[f], before);
        List<ChannelCurve> channels = [.. others];
        for (int c = 0; c < 3; c++)
        {
            float[] samples = [.. angles.Select(a => a[c])];
            if (!CurveFit.IsConstant(samples, AngleTolerance)) channels.Add(new ChannelCurve(BoneChannel.RotationX + c, CurveFit.Smooth(samples, AngleTolerance)));
        }

        return track with { Quaternion = false, Rotation = new Vector4(angles[0], 1f), Turn = null, Channels = channels };
    }

    // The track with whatever turns it over time as one quaternion curve.
    public static BoneTrack ToQuaternion(BoneTrack track, int frameCount)
    {
        if (track.Turn is not null || !track.Channels.Any(IsTurn)) return track.Quaternion ? track : track with { Quaternion = true, Rotation = track.Rotation is { } r ? Four(BoneRotation.Euler(new Vector3(r.X, r.Y, r.Z)).Quaternion) : null };
        Quaternion[] turns = Sampled(track, frameCount);
        List<RotationKey> keys = [new RotationKey(0f, turns[0])];
        int from = 0;
        while (from < frameCount)
        {
            int to = from + 1;
            while (to < frameCount && Fits(turns, from, to + 1)) to++;
            keys.Add(new RotationKey(to, turns[to]));
            from = to;
        }

        return track with { Quaternion = true, Rotation = Four(turns[0]), Turn = new RotationCurve(keys), Channels = [.. track.Channels.Where(c => !IsTurn(c))] };
    }

    private static Vector4 Four(Quaternion q) => new(q.X, q.Y, q.Z, q.W);

    // The rotation at every frame, each written the way nearest the one before.
    private static Quaternion[] Sampled(BoneTrack track, int frameCount)
    {
        BoneData unturned = new(track.Bone, -1, Vector3.Zero, BoneRotation.Euler(Vector3.Zero), Vector3.One, Vector3.Zero);
        Quaternion[] turns = new Quaternion[frameCount + 1];
        Quaternion before = Quaternion.Identity;
        for (int f = 0; f <= frameCount; f++) turns[f] = before = RotationSeries.Near(SkeletonSampler.Pose(unturned, track, f).Rotation.Quaternion, before);
        return turns;
    }

    private static bool Fits(Quaternion[] turns, int from, int to)
    {
        for (int f = from + 1; f < to; f++)
        {
            Quaternion between = Quaternion.Slerp(turns[from], turns[to], (f - from) / (float)(to - from));
            Quaternion apart = between - turns[f];
            if (apart.Length() > TurnTolerance && (between + turns[f]).Length() > TurnTolerance) return false;
        }

        return true;
    }
}
