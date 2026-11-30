using System.Buffers.Binary;
using System.Numerics;
using BfresSharp.Model.Animation;
using BfShaderSharp.Pack.Records;

namespace BfresStudio.Import;

/// <summary>Reads the curves of a BFRES animation into the studio's keys.</summary>
/// <remarks>
/// A cubic curve's file keys are the coefficients of each stretch between two keys, which become the value and slope the stretch leaves one with and arrives at the next with: the same curve exactly.
/// Linear, baked and step curves of numbers, of whole numbers and of yes and no (read as 1 and 0) are read too, as are Switch 2's compressed curves: its cubic ones, its quaternion ones, and those that
/// pack one value a key. A curve stored in any other way gives null. Switch 2 keeps the frames of some curves as whole steps from the first, of a length the curve's header gives.
/// </remarks>
internal static class CurveReader
{
    // Marks a curve whose frames are counted in steps.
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

    // The quaternion at each frame of a curve that turns a bone with all four numbers together, or null for a curve of single numbers.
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

    // A whole number is kept as what it adds to the curve's offset, whose bits are a whole number themselves.
    private static Curve? Whole(AnimCurve curve)
    {
        int start = BitConverter.SingleToInt32Bits(curve.Offset);
        return curve.KeyType == AnimCurveKeyType.Single
            ? Held(curve, curve.IntKeys.Length, i => start + curve.IntKeys[i])
            : Held(curve, curve.Keys.Length, i => start + curve.Keys[i]);
    }

    // A curve that holds each key's value until the next one.
    private static Curve? Held(AnimCurve curve, int count, Func<int, float> value)
    {
        float[] frames = Frames(curve, curve.CurveType is AnimCurveType.BakedInt or AnimCurveType.BakedBool ? count : 0);
        if (frames.Length == 0 || count < frames.Length) return null;
        return Wrapped(curve, CurveShape.Step, [.. frames.Select((f, i) => CurveKey.Smooth(f, value(i)))]);
    }

    // A baked curve lists no frames: it has a key for every one from its first.
    private static float[] Frames(AnimCurve curve, int baked) =>
        curve.Frames.Length > 0 || baked == 0 ? Times(curve) : [.. Enumerable.Range(0, baked).Select(i => curve.StartFrame + i)];

    // The frame of each key. A count of steps is unsigned, in the byte or the two bytes a frame is stored in, and the header's word holds the length of a step as a float.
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
        return Wrapped(curve, CurveShape.Cubic, [.. keys.Frames.Select((f, i) => CurveKey.Smooth(f, keys.Values[i], keys.Slopes[i]))]);
    }

    // Yes and no are packed a bit a key from the lowest, and numbers a value a key: a float as it is, or a smaller unsigned number that the curve's scale and offset spread out.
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
