namespace BfresStudio;

/// <summary>How a curve gets from one key to the next.</summary>
/// <remarks><see cref="Step"/> holds the key's value until the next key, <see cref="Linear"/> runs straight to it and <see cref="Cubic"/> follows the Hermite spline of both keys' values and slopes.</remarks>
public enum CurveShape
{
    Step,
    Linear,
    Cubic,
}

/// <summary>What a curve is before its first key and after its last.</summary>
/// <remarks><see cref="RelativeRepeat"/> repeats the keys and adds what they gained over each time through.</remarks>
public enum CurveWrap
{
    Clamp,
    Repeat,
    Mirror,
    RelativeRepeat,
}

/// <summary>One key of a curve: the value and slope it is left with, and the value and slope the curve arrives with.</summary>
/// <remarks>Slopes are per frame. <see cref="Arrive"/> differs from <see cref="Value"/> only where the curve jumps at the key.</remarks>
public readonly record struct CurveKey(float Frame, float Value, float Arrive, float InSlope = 0f, float OutSlope = 0f)
{
    public static CurveKey Smooth(float frame, float value, float slope = 0f) => new(frame, value, value, slope, slope);
}

/// <summary>A value over time, as keys in the order of their frames.</summary>
/// <remarks>Every animation of a single number is one of these, whatever way its file stored it, so that it can be sampled, shown and edited in one way.</remarks>
public sealed record Curve(CurveShape Shape, IReadOnlyList<CurveKey> Keys, CurveWrap Before = CurveWrap.Clamp, CurveWrap After = CurveWrap.Clamp)
{
    public static Curve Constant(float value) => new(CurveShape.Step, [CurveKey.Smooth(0f, value)]);

    // For a curve of yes and no, which holds 1 and 0.
    public bool IsOn(float frame) => At(frame) >= 0.5f;

    public float At(float frame)
    {
        if (Keys.Count == 0) return 0f;
        CurveKey first = Keys[0], last = Keys[^1];
        float gained = 0f, length = last.Frame - first.Frame;
        CurveWrap wrap = frame < first.Frame ? Before : frame > last.Frame ? After : CurveWrap.Clamp;
        if (wrap != CurveWrap.Clamp && length > 0f)
        {
            float times = MathF.Floor((frame - first.Frame) / length), into = frame - first.Frame - times * length;
            if (wrap == CurveWrap.Mirror && ((long)times & 1) != 0) into = length - into;
            if (wrap == CurveWrap.RelativeRepeat) gained = times * (last.Value - first.Value);
            frame = first.Frame + into;
        }

        if (frame >= last.Frame) return last.Value + gained;
        if (frame <= first.Frame) return first.Value + gained;
        int at = KeyAt(frame);
        return Between(Keys[at], Keys[at + 1], frame) + gained;
    }

    // The index of the last key at or before a frame that lies inside the keys.
    private int KeyAt(float frame)
    {
        int low = 0, high = Keys.Count - 1;
        while (high - low > 1)
        {
            int middle = (low + high) / 2;
            if (Keys[middle].Frame <= frame) low = middle;
            else high = middle;
        }

        return low;
    }

    private float Between(in CurveKey from, in CurveKey to, float frame)
    {
        float span = to.Frame - from.Frame;
        if (Shape == CurveShape.Step || span <= 0f) return from.Value;
        float t = (frame - from.Frame) / span;
        if (Shape == CurveShape.Linear) return from.Value + (to.Arrive - from.Value) * t;
        float t2 = t * t, t3 = t2 * t;
        return (2f * t3 - 3f * t2 + 1f) * from.Value + (t3 - 2f * t2 + t) * span * from.OutSlope
            + (-2f * t3 + 3f * t2) * to.Arrive + (t3 - t2) * span * to.InSlope;
    }
}
