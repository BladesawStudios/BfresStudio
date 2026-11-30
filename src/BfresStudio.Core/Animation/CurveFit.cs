namespace BfresStudio;

/// <summary>Makes a curve of few keys from the value at every frame.</summary>
/// <remarks>
/// The samples are the values at frames 0, 1, 2 and so on. A fitted curve passes within the tolerance of every one of them, and between two frames it does not swing past the values it runs between.
/// </remarks>
public static class CurveFit
{
    // Whether every sample is within the tolerance of the first.
    public static bool IsConstant(IReadOnlyList<float> samples, float tolerance) => samples.All(v => MathF.Abs(v - samples[0]) <= tolerance);

    // A curve that holds each value until the next: a key where the value changes, and one at the last frame.
    public static Curve Stepped(IReadOnlyList<float> samples)
    {
        List<CurveKey> keys = [];
        for (int i = 0; i < samples.Count; i++)
            if (i == 0 || i == samples.Count - 1 || samples[i] != samples[i - 1]) keys.Add(CurveKey.Smooth(i, samples[i]));
        return new Curve(CurveShape.Step, keys);
    }

    // A cubic curve: from each key, the farthest next key whose stretch still passes every sample between them.
    public static Curve Smooth(IReadOnlyList<float> samples, float tolerance)
    {
        if (samples.Count < 2 || IsConstant(samples, tolerance)) return Curve.Constant(samples.Count > 0 ? samples[0] : 0f);
        List<CurveKey> keys = [CurveKey.Smooth(0f, samples[0], Slope(samples, 0))];
        int from = 0;
        while (from < samples.Count - 1)
        {
            int to = from + 1;
            while (to + 1 < samples.Count && Fits(samples, from, to + 1, tolerance)) to++;
            keys.Add(CurveKey.Smooth(to, samples[to], Slope(samples, to)));
            from = to;
        }

        return new Curve(CurveShape.Cubic, keys);
    }

    // The slope a key has: the average of the steps on both sides, held back so that the curve does not overshoot, and none where the value turns round.
    private static float Slope(IReadOnlyList<float> samples, int at)
    {
        if (at == 0) return samples[1] - samples[0];
        if (at == samples.Count - 1) return samples[at] - samples[at - 1];
        float before = samples[at] - samples[at - 1], after = samples[at + 1] - samples[at];
        if (before * after <= 0f) return 0f;
        float limit = 3f * MathF.Min(MathF.Abs(before), MathF.Abs(after));
        return Math.Clamp((before + after) / 2f, -limit, limit);
    }

    private static bool Fits(IReadOnlyList<float> samples, int from, int to, float tolerance)
    {
        Curve stretch = new(CurveShape.Cubic, [CurveKey.Smooth(from, samples[from], Slope(samples, from)), CurveKey.Smooth(to, samples[to], Slope(samples, to))]);
        for (int frame = from; frame < to; frame++)
        {
            if (MathF.Abs(stretch.At(frame) - samples[frame]) > tolerance) return false;
            float step = samples[frame + 1] - samples[frame];
            if (MathF.Abs(stretch.At(frame + 0.5f) - (samples[frame] + step / 2f)) > tolerance + MathF.Abs(step) / 4f) return false;
        }

        return true;
    }
}
