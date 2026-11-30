using System.Buffers.Binary;
using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>Stores the studio's curves the way a Switch animation keeps them, plain or in Switch 2's compressed form.</summary>
/// <remarks>
/// A cubic curve is stored as the coefficients of each stretch, or on Switch 2 as a value and a slope a key, with a key the curve jumps at written twice. Whole numbers are stored as what they add to the lowest of them, in as few bytes as hold that.
/// </remarks>
internal static class CurveWriter
{
    // Marks a compressed curve whose keys are plain numbers, as a rotation curve's four a key are.
    private const ushort PlainKeys = 0x80;

    public static AnimCurve Float(Curve curve, uint offset, bool compressed)
    {
        List<CurveKey> keys = Keys(curve);
        AnimCurveType type = curve.Shape switch { CurveShape.Cubic => AnimCurveType.Cubic, CurveShape.Linear => AnimCurveType.Linear, _ => AnimCurveType.StepFloat };
        if (compressed) return Compressed(curve, keys, offset, type);
        AnimCurve stored = Start(curve, [.. keys.Select(k => k.Frame)], offset, type, AnimCurveKeyType.Single, false);
        stored.Keys = curve.Shape switch
        {
            CurveShape.Cubic => [.. keys.SelectMany((_, i) => Coefficients(keys, i))],
            CurveShape.Linear => [.. keys.SelectMany((k, i) => new[] { k.Value, i + 1 < keys.Count ? keys[i + 1].Arrive - k.Value : 0f })],
            _ => [.. keys.Select(k => k.Value)],
        };
        stored.Delta = keys[^1].Value - keys[0].Value;
        return stored;
    }

    public static AnimCurve Whole(Curve curve, uint offset, bool compressed)
    {
        List<CurveKey> keys = Keys(curve);
        int[] values = [.. keys.Select(k => (int)MathF.Round(k.Value))];
        int low = values.Min();
        long range = (long)values.Max() - low;
        // Compressed keys are unsigned and plain ones signed.
        AnimCurveKeyType size = range <= (compressed ? byte.MaxValue : sbyte.MaxValue) ? AnimCurveKeyType.SByte
            : range <= (compressed ? ushort.MaxValue : short.MaxValue) ? AnimCurveKeyType.Int16 : AnimCurveKeyType.Single;
        AnimCurve stored = Start(curve, [.. keys.Select(k => k.Frame)], offset, AnimCurveType.StepInt, size, compressed);
        if (!compressed)
        {
            stored.Offset = BitConverter.Int32BitsToSingle(low);
            if (size == AnimCurveKeyType.Single) stored.IntKeys = [.. values.Select(v => v - low)];
            else stored.Keys = [.. values.Select(v => (float)(v - low))];
            return stored;
        }

        int width = size switch { AnimCurveKeyType.SByte => 1, AnimCurveKeyType.Int16 => 2, _ => 4 };
        byte[] data = new byte[values.Length * width];
        for (int i = 0; i < values.Length; i++)
        {
            if (width == 1) data[i] = (byte)(values[i] - low);
            else if (width == 2) BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i * 2), (ushort)(values[i] - low));
            else BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(i * 4), values[i]);
        }

        if (width < 4) stored.Offset = low;
        stored.CompressedKeyData = data;
        return stored;
    }

    public static AnimCurve Bool(Curve curve, uint offset, bool compressed)
    {
        List<CurveKey> keys = Keys(curve);
        bool[] on = [.. keys.Select(k => k.Value >= 0.5f)];
        AnimCurve stored = Start(curve, [.. keys.Select(k => k.Frame)], offset, AnimCurveType.StepBool, compressed ? AnimCurveKeyType.SByte : AnimCurveKeyType.Single, compressed);
        if (!compressed) stored.BoolKeys = on;
        else
        {
            byte[] data = new byte[(on.Length + 7) / 8];
            for (int i = 0; i < on.Length; i++)
                if (on[i]) data[i / 8] |= (byte)(1 << (i % 8));
            stored.CompressedKeyData = data;
        }

        return stored;
    }

    // A Switch 2 curve that turns a bone with all four numbers of a quaternion together.
    public static AnimCurve Rotation(RotationCurve curve, uint offset)
    {
        IReadOnlyList<RotationKey> keys = curve.Keys;
        AnimCurve stored = Start(null, [.. keys.Select(k => k.Frame)], offset, AnimCurveType.Cubic, AnimCurveKeyType.Single, true);
        stored.Flags |= PlainKeys;
        stored.Keys = [.. keys.SelectMany(k => new[] { k.Rotation.X, k.Rotation.Y, k.Rotation.Z, k.Rotation.W })];
        return stored;
    }

    private static List<CurveKey> Keys(Curve curve) => curve.Keys.Count > 0 ? [.. curve.Keys] : [CurveKey.Smooth(0f, 0f)];

    private static AnimCurve Start(Curve? wraps, float[] frames, uint offset, AnimCurveType type, AnimCurveKeyType size, bool compressed)
    {
        AnimCurve stored = new() { AnimDataOffset = offset, Frames = frames, StartFrame = frames[0], EndFrame = frames[^1], Scale = 1f };
        // Frames go in a byte where all are whole and small, in a 16-bit number of thirty-seconds where that holds them exactly, and otherwise in a float.
        stored.FrameType = frames.All(f => f is >= 0f and <= byte.MaxValue && f == MathF.Floor(f)) ? AnimCurveFrameType.Byte
            : frames.All(f => MathF.Abs(f) < 1024f && f * 32f == MathF.Floor(f * 32f)) ? AnimCurveFrameType.Decimal10x5 : AnimCurveFrameType.Single;
        stored.KeyType = size;
        stored.CurveType = type;
        if (compressed) stored.Flags |= AnimCurve.CompressedFlag;
        stored.PreWrap = (WrapMode)(int)(wraps?.Before ?? CurveWrap.Clamp);
        stored.PostWrap = (WrapMode)(int)(wraps?.After ?? CurveWrap.Clamp);
        return stored;
    }

    private static float[] Coefficients(List<CurveKey> keys, int at)
    {
        CurveKey from = keys[at];
        if (at + 1 >= keys.Count) return [from.Value, 0f, 0f, 0f];
        CurveKey to = keys[at + 1];
        float span = to.Frame - from.Frame, rise = to.Arrive - from.Value, leave = from.OutSlope * span, arrive = to.InSlope * span;
        return [from.Value, leave, 3f * rise - 2f * leave - arrive, -2f * rise + leave + arrive];
    }

    private static AnimCurve Compressed(Curve curve, List<CurveKey> keys, uint offset, AnimCurveType type)
    {
        bool cubic = type == AnimCurveType.Cubic;
        List<(float Frame, float Value, float Slope)> split = [];
        for (int i = 0; i < keys.Count; i++)
        {
            CurveKey key = keys[i];
            bool jumps = i > 0 && type != AnimCurveType.StepFloat && (key.Arrive != key.Value || (cubic && key.InSlope != key.OutSlope));
            if (jumps) split.Add((key.Frame, key.Arrive, key.InSlope));
            split.Add((key.Frame, key.Value, key.OutSlope));
        }

        int width = cubic ? 8 : 4;
        byte[] data = new byte[split.Count * width];
        for (int i = 0; i < split.Count; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(i * width), split[i].Value);
            if (cubic) BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(i * width + 4), split[i].Slope);
        }

        AnimCurve stored = Start(curve, [.. split.Select(k => k.Frame)], offset, type, AnimCurveKeyType.Single, true);
        stored.CompressedKeyData = data;
        stored.Delta = split[^1].Value - split[0].Value;
        return stored;
    }
}
