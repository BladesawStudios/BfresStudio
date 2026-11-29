using System.Numerics;
using BfresSharp.Model.Animation;
using BfShaderSharp.Pack.Records;

namespace BfresStudio.Import;

/// <summary>Reads the curves of a BFRES animation into the studio's keys.</summary>
/// <remarks>
/// A cubic curve's file keys are the coefficients of each stretch between two keys, which become the value and slope the stretch leaves one with and arrives at the next with: the same curve exactly.
/// Linear, baked and float step curves, Switch 2's compressed cubic ones and its quaternion ones are read too. A curve stored in any other way gives null.
/// </remarks>
internal static class CurveReader
{
    public static Curve? Floats(AnimCurve curve)
    {
        if (curve.IsCompressed && curve.CompressedKeyData.Length > 0) return Compressed(curve);
        if (curve.CurveType is not (AnimCurveType.Cubic or AnimCurveType.Linear or AnimCurveType.BakedFloat or AnimCurveType.StepFloat)) return null;
        float[] frames = Frames(curve);
        int per = curve.ElementsPerKey;
        if (frames.Length == 0 || curve.Keys.Length < frames.Length * per) return null;
        CurveKey[] keys = curve.CurveType == AnimCurveType.Cubic ? Cubic(curve, frames) : Straight(curve, frames, per);
        CurveShape shape = curve.CurveType switch { AnimCurveType.Cubic => CurveShape.Cubic, AnimCurveType.StepFloat => CurveShape.Step, _ => CurveShape.Linear };
        return new Curve(shape, keys, (CurveWrap)curve.PreWrap, (CurveWrap)curve.PostWrap);
    }

    // The quaternion at each frame of a curve that turns a bone with all four numbers together, or null for a curve of single numbers.
    public static RotationCurve? Rotation(AnimCurve curve)
    {
        CurveRecord record = Record(curve);
        if (!CurveDecoder.IsRotation(record)) return null;
        QuaternionKeys keys = CurveDecoder.DecodeRotation(record);
        return new RotationCurve([.. keys.Frames.Select((f, i) => new RotationKey(f, Quaternion.Normalize(new Quaternion(keys.Values[i][0], keys.Values[i][1], keys.Values[i][2], keys.Values[i][3]))))]);
    }

    // A baked curve lists no frames: it has a key for every one from its first.
    private static float[] Frames(AnimCurve curve) => curve.Frames.Length > 0 || curve.CurveType != AnimCurveType.BakedFloat
        ? curve.Frames
        : [.. Enumerable.Range(0, curve.Keys.Length).Select(i => curve.StartFrame + i)];

    private static CurveKey[] Cubic(AnimCurve curve, float[] frames)
    {
        CurveKey[] keys = new CurveKey[frames.Length];
        float arrive = 0f, slope = 0f;
        for (int i = 0; i < frames.Length; i++)
        {
            ReadOnlySpan<float> c = curve.Keys.AsSpan(i * 4, 4);
            float value = curve.Offset + c[0] * curve.Scale;
            float span = i + 1 < frames.Length ? frames[i + 1] - frames[i] : 0f;
            // The last key leads nowhere, and a key that shares its frame with the next is only arrived at.
            float leave = span > 0f ? c[1] * curve.Scale / span : slope;
            keys[i] = i == 0 ? CurveKey.Smooth(frames[i], value, leave) : new CurveKey(frames[i], value, arrive, slope, leave);
            arrive = curve.Offset + (c[0] + c[1] + c[2] + c[3]) * curve.Scale;
            slope = span > 0f ? (c[1] + 2f * c[2] + 3f * c[3]) * curve.Scale / span : 0f;
        }

        return keys;
    }

    // A linear key is a value and the step to where its stretch ends; baked and step keys are the value alone.
    private static CurveKey[] Straight(AnimCurve curve, float[] frames, int per)
    {
        CurveKey[] keys = new CurveKey[frames.Length];
        for (int i = 0; i < frames.Length; i++)
        {
            float value = curve.Offset + curve.Keys[i * per] * curve.Scale;
            float arrive = i > 0 && per == 2 ? curve.Offset + (curve.Keys[(i - 1) * per] + curve.Keys[(i - 1) * per + 1]) * curve.Scale : value;
            keys[i] = new CurveKey(frames[i], value, arrive);
        }

        return keys;
    }

    private static Curve? Compressed(AnimCurve curve)
    {
        CurveRecord record = Record(curve);
        if (!CurveDecoder.CanDecode(record)) return null;
        HermiteKeys keys = CurveDecoder.Decode(record);
        return new Curve(CurveShape.Cubic, [.. keys.Frames.Select((f, i) => CurveKey.Smooth(f, keys.Values[i], keys.Slopes[i]))], (CurveWrap)curve.PreWrap, (CurveWrap)curve.PostWrap);
    }

    private static CurveRecord Record(AnimCurve c) =>
        new(c.Flags, c.AnimDataOffset, c.StartFrame, c.EndFrame, c.Scale, c.Offset, c.Delta, c.CompressedHeaderWord, c.Frames, c.Keys, c.IntKeys, [], c.CompressedKeyData);
}
