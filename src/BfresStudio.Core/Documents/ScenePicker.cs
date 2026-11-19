using System.Numerics;

namespace BfresStudio;

/// <summary>What a click in the viewport landed on.</summary>
public readonly record struct Pick(ShapeSelection? Shape, BoneSelection? Bone);

/// <summary>Finds the shape or bone under a point of the viewport.</summary>
/// <remarks>
/// A ray through the point is tested against every triangle (Möller–Trumbore) for the nearest shape. A bone is a segment from its parent's joint to its own, hit when its projection passes within
/// <see cref="BoneReach"/> pixels of the point; it wins over a shape only when it is not behind the surface the ray hit, so bones inside a body can still be picked from outside only where nothing covers them.
/// </remarks>
public static class ScenePicker
{
    public const float BoneReach = 7f;

    /// <param name="viewProjection">The matrix the scene is drawn with.</param>
    /// <param name="pixel">The point, in pixels from the top-left of the viewport image.</param>
    public static Pick Pick(ModelDocument document, in Matrix4x4 viewProjection, Vector2 size, Vector2 pixel, bool includeBones, IReadOnlySet<MaterialSelection>? hidden = null, IReadOnlySet<ShapeSelection>? hiddenShapes = null, IReadOnlySet<BoneSelection>? hiddenBones = null)
    {
        if (size.X < 1f || size.Y < 1f || !Matrix4x4.Invert(viewProjection, out Matrix4x4 inverse)) return default;
        Vector2 ndc = new(pixel.X / size.X * 2f - 1f, 1f - pixel.Y / size.Y * 2f);
        Vector3 near = Unproject(inverse, new Vector3(ndc, -1f)), far = Unproject(inverse, new Vector3(ndc, 1f));
        Vector3 origin = near, direction = Vector3.Normalize(far - near);

        ShapeSelection? shape = null;
        float shapeT = float.PositiveInfinity;
        for (int m = 0; m < document.Models.Count; m++)
            for (int s = 0; s < document.Models[m].Shapes.Count; s++)
            {
                if (hidden is not null && hidden.Contains(new MaterialSelection(m, document.Models[m].Shapes[s].MaterialIndex))) continue;
                if (hiddenShapes is not null && hiddenShapes.Contains(new ShapeSelection(m, s))) continue;
                float t = Nearest(document.Models[m].Shapes[s], origin, direction);
                if (t < shapeT)
                {
                    shapeT = t;
                    shape = new ShapeSelection(m, s);
                }
            }

        BoneSelection? bone = null;
        if (includeBones)
        {
            float best = BoneReach;
            for (int m = 0; m < document.Models.Count; m++)
            {
                IReadOnlyList<BoneData> bones = document.Models[m].Skeleton;
                SkeletonLayout.Segment[] segments = SkeletonLayout.Build(bones, MaxBoneLength(document)).Segments;
                for (int i = 0; i < bones.Count; i++)
                {
                    if (!bones[i].Visible || hiddenBones?.Contains(new BoneSelection(m, i)) == true) continue;
                    Vector3 a = segments[i].Head, b = segments[i].Tail;
                    if (!Project(viewProjection, a, size, out Vector2 pa) || !Project(viewProjection, b, size, out Vector2 pb)) continue;
                    float along = Closest(pixel, pa, pb, out float distance);
                    if (distance >= best) continue;
                    float t = Vector3.Dot(Vector3.Lerp(a, b, along) - origin, direction);
                    if (t > shapeT + 1e-3f) continue;
                    best = distance;
                    bone = new BoneSelection(m, i);
                }
            }
        }

        return bone is not null ? new Pick(null, bone) : new Pick(shape, null);
    }

    /// <summary>The longest a bone is drawn: a seventh of the model's diagonal.</summary>
    public static float MaxBoneLength(ModelDocument document)
    {
        (Vector3 min, Vector3 max) = document.Bounds;
        return Math.Max((max - min).Length() * 0.15f, 0.01f);
    }

    private static Vector3 Unproject(in Matrix4x4 inverse, Vector3 ndc)
    {
        Vector4 p = Vector4.Transform(new Vector4(ndc, 1f), inverse);
        return new Vector3(p.X, p.Y, p.Z) / p.W;
    }

    private static bool Project(in Matrix4x4 viewProjection, Vector3 point, Vector2 size, out Vector2 pixel)
    {
        Vector4 p = Vector4.Transform(new Vector4(point, 1f), viewProjection);
        pixel = default;
        if (p.W <= 1e-6f) return false;
        pixel = new Vector2((p.X / p.W * 0.5f + 0.5f) * size.X, (0.5f - p.Y / p.W * 0.5f) * size.Y);
        return true;
    }

    // The point of the segment nearest to the pixel, as a fraction along it, and how far away it is.
    private static float Closest(Vector2 point, Vector2 a, Vector2 b, out float distance)
    {
        Vector2 ab = b - a;
        float length = ab.LengthSquared(), t = length < 1e-6f ? 0f : Math.Clamp(Vector2.Dot(point - a, ab) / length, 0f, 1f);
        distance = Vector2.Distance(point, a + ab * t);
        return t;
    }

    /// <summary>The distance along the ray to the nearest triangle of the shape, or infinity.</summary>
    public static float Nearest(ShapeData shape, Vector3 origin, Vector3 direction)
    {
        // The box first, so most shapes cost nothing.
        if (!HitsBox(shape.Min, shape.Max, origin, direction)) return float.PositiveInfinity;
        float best = float.PositiveInfinity;
        float[] p = shape.Positions;
        uint[] indices = shape.Indices;
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            int i0 = (int)indices[i] * 3, i1 = (int)indices[i + 1] * 3, i2 = (int)indices[i + 2] * 3;
            if (i0 + 2 >= p.Length || i1 + 2 >= p.Length || i2 + 2 >= p.Length) continue;
            Vector3 v0 = new(p[i0], p[i0 + 1], p[i0 + 2]), e1 = new Vector3(p[i1], p[i1 + 1], p[i1 + 2]) - v0, e2 = new Vector3(p[i2], p[i2 + 1], p[i2 + 2]) - v0;
            Vector3 h = Vector3.Cross(direction, e2);
            float a = Vector3.Dot(e1, h);
            if (MathF.Abs(a) < 1e-12f) continue;
            float f = 1f / a;
            Vector3 s = origin - v0;
            float u = f * Vector3.Dot(s, h);
            if (u < 0f || u > 1f) continue;
            Vector3 q = Vector3.Cross(s, e1);
            float v = f * Vector3.Dot(direction, q);
            if (v < 0f || u + v > 1f) continue;
            float t = f * Vector3.Dot(e2, q);
            if (t > 0f && t < best) best = t;
        }

        return best;
    }

    private static bool HitsBox(Vector3 min, Vector3 max, Vector3 origin, Vector3 direction)
    {
        float near = float.NegativeInfinity, far = float.PositiveInfinity;
        for (int axis = 0; axis < 3; axis++)
        {
            float o = origin[axis], d = direction[axis], lo = min[axis], hi = max[axis];
            if (MathF.Abs(d) < 1e-12f)
            {
                if (o < lo || o > hi) return false;
                continue;
            }

            float t0 = (lo - o) / d, t1 = (hi - o) / d;
            if (t0 > t1) (t0, t1) = (t1, t0);
            near = MathF.Max(near, t0);
            far = MathF.Min(far, t1);
            if (near > far) return false;
        }

        return far >= 0f;
    }
}
