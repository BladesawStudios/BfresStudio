using System.Buffers.Binary;
using System.Numerics;
using BfresSharp.Model.Animation;
using BfShaderSharp.Pack.Records;

namespace BfresStudio.Import;

/// <summary>Reads the curves of a BFRES animation into the studio's keys.</summary>
/// <remarks>
/// Cubic coefficients become the same curve as values and slopes. Linear, baked and step curves and Switch 2's compressed ones are read too; anything else gives null. Some Switch 2 curves store
/// frames as whole steps, sized by the header.
/// </remarks>
internal static class CurveReader
{
    // Frames counted in steps.
    private const ushort Stepped = 0x400;

    public static Curve? Values(AnimCurve curve)
    {
        if (curve.IsCompressed && curve.CompressedKeyData.Length > 0) return curve.CurveType == AnimCurveType.Cubic ? Compressed(curve) : Packed(curve);
        return curve.CurveType switch
        {
            AnimCurveType.Cubic or AnimCurveType.Linear or AnimCurveType.BakedFloat or AnimCurveType.StepFloat => Real(curve),
            AnimCurveType.StepInt or AnimCurveType.BakedInt => Whole(curve),
            AnimCurveType.StepBool or AnimCurveType.BakedBool => Held(curve, curve.BoolKeys.Length, i => curve.BoolKeys[i] ? 1f : 0f),
            _ => null,
        };
    }

    public static bool IsWhole(AnimCurve curve) => curve.CurveType is AnimCurveType.StepInt or AnimCurveType.BakedInt;

    // Null for a single-value curve.
    public static RotationCurve? Rotation(AnimCurve curve)
    {
        CurveRecord record = Record(curve);
        if (!CurveDecoder.IsRotation(record)) return null;
        QuaternionKeys keys = CurveDecoder.DecodeRotation(record);
        return new RotationCurve([.. keys.Frames.Select((f, i) => new RotationKey(f, Quaternion.Normalize(new Quaternion(keys.Values[i][0], keys.Values[i][1], keys.Values[i][2], keys.Values[i][3]))))]);
    }

    private static Curve? Real(AnimCurve curve)
    {
        float[] frames = Frames(curve, curve.CurveType == AnimCurveType.BakedFloat ? curve.Keys.Length : 0);
        int per = curve.ElementsPerKey;
        if (frames.Length == 0 || curve.Keys.Length < frames.Length * per) return null;
        CurveKey[] keys = curve.CurveType == AnimCurveType.Cubic ? Cubic(curve, frames) : Straight(curve, frames, per);
        CurveShape shape = curve.CurveType switch { AnimCurveType.Cubic => CurveShape.Cubic, AnimCurveType.StepFloat => CurveShape.Step, _ => CurveShape.Linear };
        return Wrapped(curve, shape, keys);
    }

    // Integer curves store deltas from an integer offset.
    private static Curve? Whole(AnimCurve curve)
    {
        int start = BitConverter.SingleToInt32Bits(curve.Offset);
        return curve.KeyType == AnimCurveKeyType.Single
            ? Held(curve, curve.IntKeys.Length, i => start + curve.IntKeys[i])
            : Held(curve, curve.Keys.Length, i => start + curve.Keys[i]);
    }

    private static Curve? Held(AnimCurve curve, int count, Func<int, float> value)
    {
        float[] frames = Frames(curve, curve.CurveType is AnimCurveType.BakedInt or AnimCurveType.BakedBool ? count : 0);
        if (frames.Length == 0 || count < frames.Length) return null;
        return Wrapped(curve, CurveShape.Step, [.. frames.Select((f, i) => CurveKey.Smooth(f, value(i)))]);
    }

    // Baked curves have a key on every frame and list none.
    private static float[] Frames(AnimCurve curve, int baked) =>
        curve.Frames.Length > 0 || baked == 0 ? Times(curve) : [.. Enumerable.Range(0, baked).Select(i => curve.StartFrame + i)];

    // A step count is unsigned, one or two bytes, with the step length as a float in the header.
    private static float[] Times(AnimCurve curve)
    {
        if ((curve.Flags & Stepped) == 0) return curve.Frames;
        float step = BitConverter.UInt32BitsToSingle(curve.CompressedHeaderWord);
        float Count(float stored) => curve.FrameType switch
        {
            AnimCurveFrameType.Byte => (byte)(int)stored,
            AnimCurveFrameType.Decimal10x5 => (ushort)(int)MathF.Round(stored * 32f),
            _ => stored,
        };
        return [.. curve.Frames.Select(f => curve.StartFrame + Count(f) * step)];
    }

    private static CurveKey[] Cubic(AnimCurve curve, float[] frames)
    {
        CurveKey[] keys = new CurveKey[frames.Length];
        float arrive = 0f, slope = 0f;
        for (int i = 0; i < frames.Length; i++)
        {
            ReadOnlySpan<float> c = curve.Keys.AsSpan(i * 4, 4);
            float value = curve.Offset + c[0] * curve.Scale;
            float span = i + 1 < frames.Length ? frames[i + 1] - frames[i] : 0f;
            // The last key has no outgoing slope; one sharing a frame is only arrived at.
            float leave = span > 0f ? c[1] * curve.Scale / span : slope;
            keys[i] = i == 0 ? CurveKey.Smooth(frames[i], value, leave) : new CurveKey(frames[i], value, arrive, slope, leave);
            arrive = curve.Offset + (c[0] + c[1] + c[2] + c[3]) * curve.Scale;
            slope = span > 0f ? (c[1] + 2f * c[2] + 3f * c[3]) * curve.Scale / span : 0f;
        }

        return keys;
    }

    // Linear keys are a value and a delta; baked and step keys just the value.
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
        return Wrapped(curve, CurveShape.Cubic, [.. keys.Frames.Select((f, i) => CurveKey.Smooth(f, keys.Values[i], keys.Slopes[i]))]);
    }

    // Booleans are one bit per key, lowest first; numbers a float or a small unsigned value scaled and offset.
    private static Curve? Packed(AnimCurve curve)
    {
        float[] frames = Times(curve);
        byte[] data = curve.CompressedKeyData;
        int bits = curve.CurveType == AnimCurveType.StepBool ? 1 : curve.KeyType switch { AnimCurveKeyType.Single => 32, AnimCurveKeyType.Int16 => 16, _ => 8 };
        if (curve.CurveType is not (AnimCurveType.StepBool or AnimCurveType.StepInt or AnimCurveType.StepFloat or AnimCurveType.Linear)) return null;
        if (frames.Length == 0 || data.Length * 8 < frames.Length * bits) return null;
        float Value(int i) => bits switch
        {
            1 => (data[i / 8] >> (i % 8)) & 1,
            32 => BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(i * 4)),
            16 => curve.Offset + BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(i * 2)) * curve.Scale,
            _ => curve.Offset + data[i] * curve.Scale,
        };

        CurveShape shape = curve.CurveType == AnimCurveType.Linear ? CurveShape.Linear : CurveShape.Step;
        return Wrapped(curve, shape, [.. frames.Select((f, i) => CurveKey.Smooth(f, Value(i)))]);
    }

    private static Curve Wrapped(AnimCurve curve, CurveShape shape, CurveKey[] keys) => new(shape, keys, (CurveWrap)curve.PreWrap, (CurveWrap)curve.PostWrap);

    private static CurveRecord Record(AnimCurve c) =>
        new(c.Flags, c.AnimDataOffset, c.StartFrame, c.EndFrame, c.Scale, c.Offset, c.Delta, c.CompressedHeaderWord, Times(c), c.Keys, c.IntKeys, [], c.CompressedKeyData);
}
