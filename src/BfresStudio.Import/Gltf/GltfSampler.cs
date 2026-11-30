using System.Numerics;

namespace BfresStudio.Import;

/// <summary>A property of a glTF animation over time, sampled the way glTF says each of its interpolations runs, or as some tools turn instead.</summary>
/// <remarks><see cref="Width"/> numbers make one value. A rotation is a quaternion and turns along the shorter arc, evenly, or straight from number to number where that is asked for.</remarks>
internal sealed record GltfSampler(float[] Times, float[] Values, string Interpolation, bool Rotation, int Width)
{
    // The room a time stored as a float is given around a key's own.
    private const float Near = 1e-4f;

    public bool Stepped => Interpolation == "STEP";

    private bool Spline => Interpolation == "CUBICSPLINE";

    public static GltfSampler Of(float[] times, float[] values, string? interpolation, bool rotation)
    {
        interpolation ??= "LINEAR";
        int per = times.Length * (interpolation == "CUBICSPLINE" ? 3 : 1);
        if (values.Length == 0 || values.Length % per != 0 || (rotation && values.Length / per != 4)) throw new InvalidDataException("An animation of the file has a different number of values than times.");
        return new GltfSampler(times, values, interpolation, rotation, values.Length / per);
    }

    public void At(float time, Span<float> into, bool straight = false)
    {
        int at = Array.BinarySearch(Times, time + Near);
        if (at < 0) at = ~at - 1;
        if (at < 0) at = 0;
        if (at >= Times.Length - 1 || time <= Times[at] + Near || Stepped)
        {
            Key(at).CopyTo(into);
            return;
        }

        float span = Times[at + 1] - Times[at], t = Math.Clamp((time - Times[at]) / span, 0f, 1f);
        if (Spline) Hermite(at, t, span, into);
        else if (Rotation) Turn(straight ? Quaternion.Lerp(Read(Key(at)), Read(Key(at + 1)), t) : Quaternion.Slerp(Read(Key(at)), Read(Key(at + 1)), t), into);
        else
        {
            ReadOnlySpan<float> from = Key(at), to = Key(at + 1);
            for (int i = 0; i < Width; i++) into[i] = from[i] + (to[i] - from[i]) * t;
        }
    }

    // A spline keeps for each time the slope into it, its value and the slope out of it.
    private ReadOnlySpan<float> Key(int at) => Values.AsSpan((Spline ? at * 3 + 1 : at) * Width, Width);

    private void Hermite(int at, float t, float span, Span<float> into)
    {
        ReadOnlySpan<float> from = Key(at), to = Key(at + 1), leave = Values.AsSpan((at * 3 + 2) * Width, Width), arrive = Values.AsSpan((at + 1) * 3 * Width, Width);
        float t2 = t * t, t3 = t2 * t;
        for (int i = 0; i < Width; i++)
            into[i] = (2f * t3 - 3f * t2 + 1f) * from[i] + (t3 - 2f * t2 + t) * span * leave[i] + (-2f * t3 + 3f * t2) * to[i] + (t3 - t2) * span * arrive[i];
        if (Rotation) Turn(Quaternion.Normalize(Read(into)), into);
    }

    private static Quaternion Read(ReadOnlySpan<float> v) => new(v[0], v[1], v[2], v[3]);

    private static void Turn(Quaternion q, Span<float> into) => (into[0], into[1], into[2], into[3]) = (q.X, q.Y, q.Z, q.W);
}
