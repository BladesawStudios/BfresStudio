using System.Numerics;

namespace BfresStudio;

/// <summary>The box around a skinned shape in any pose, without moving its vertices.</summary>
/// <remarks>
/// It keeps, for each bone that pulls on the shape, the box around the vertices that bone pulls. A posed box is the box around all of those, each moved by its bone, which holds every vertex since a vertex
/// lands between the places its bones would put it.
/// </remarks>
public sealed class SkinBounds
{
    private readonly List<(int Bone, Vector3 Middle, Vector3 Half)> _parts = [];

    public SkinBounds(ShapeData shape)
    {
        Bind = (shape.Min, shape.Max);
        if (shape.Skin is not { } skin) return;
        Dictionary<int, (Vector3 Min, Vector3 Max)> boxes = [];
        for (int k = 0; k < skin.Weights.Length; k++)
        {
            if (skin.Weights[k] <= 0f) continue;
            int v = k / skin.Influences, bone = skin.Bones[k];
            Vector3 at = new(shape.Positions[v * 3], shape.Positions[v * 3 + 1], shape.Positions[v * 3 + 2]);
            boxes[bone] = boxes.TryGetValue(bone, out var box) ? (Vector3.Min(box.Min, at), Vector3.Max(box.Max, at)) : (at, at);
        }

        foreach (var (bone, box) in boxes) _parts.Add((bone, (box.Min + box.Max) / 2f, (box.Max - box.Min) / 2f));
    }

    // The box in the bind pose.
    public (Vector3 Min, Vector3 Max) Bind { get; }

    public (Vector3 Min, Vector3 Max) Posed(Matrix4x4[] skin)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (var (bone, middle, half) in _parts)
        {
            if ((uint)bone >= (uint)skin.Length) continue;
            Matrix4x4 m = skin[bone];
            Vector3 at = Vector3.Transform(middle, m);
            Vector3 reach = new(
                MathF.Abs(m.M11) * half.X + MathF.Abs(m.M21) * half.Y + MathF.Abs(m.M31) * half.Z,
                MathF.Abs(m.M12) * half.X + MathF.Abs(m.M22) * half.Y + MathF.Abs(m.M32) * half.Z,
                MathF.Abs(m.M13) * half.X + MathF.Abs(m.M23) * half.Y + MathF.Abs(m.M33) * half.Z);
            min = Vector3.Min(min, at - reach);
            max = Vector3.Max(max, at + reach);
        }

        return min.X <= max.X ? (min, max) : Bind;
    }
}
