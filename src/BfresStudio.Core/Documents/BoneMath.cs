using System.Numerics;

namespace BfresStudio;

/// <summary>How a skeleton takes its bones' scales.</summary>
/// <remarks>With <see cref="None"/> a scale is no part of the pose. Under <see cref="Maya"/> and <see cref="Softimage"/> a bone that compensates is not stretched by its parent's own scale. The numbers are the file's.</remarks>
public enum BoneScaling
{
    None,
    Standard,
    Maya,
    Softimage,
}

/// <summary>One bone's transform within its parent, ready to be placed.</summary>
/// <remarks><see cref="Compensate"/> is the bone's segment scale compensation.</remarks>
public readonly record struct BoneLocal(int Parent, Vector3 Scale, Matrix4x4 Rotation, Vector3 Position, bool Compensate)
{
    public static BoneLocal Of(BoneData bone) => new(bone.Parent, bone.Scale, bone.Rotation.Matrix, bone.Position, bone.Compensate);
}

/// <summary>Bone arithmetic shared by the readers, the editor and the animation sampler.</summary>
/// <remarks>Matrices are row-vector ones, as <see cref="Matrix4x4"/> makes them, so a bone's place is its local matrix times its parent's.</remarks>
public static class BoneMath
{
    /// <summary>The angles about X, Y and Z (radians) whose rotations applied in that order make this matrix, as the file's Euler bones compose them (row-vector convention).</summary>
    public static Vector3 EulerXyz(Matrix4x4 m)
    {
        // Taken with the cosine as well as the sine, the middle angle stays exact where it nears a right angle.
        float b = MathF.Atan2(-m.M13, MathF.Sqrt(m.M11 * m.M11 + m.M12 * m.M12));
        if (MathF.Abs(m.M13) < 0.99999f) return new Vector3(MathF.Atan2(m.M23, m.M33), b, MathF.Atan2(m.M12, m.M11));
        return new Vector3(MathF.Atan2(-m.M32, m.M22), b, 0f);
    }

    // Every bone's matrix in model space, in the order the bones are given, whatever order their parents come in.
    public static Matrix4x4[] World(IReadOnlyList<BoneLocal> bones, BoneScaling scaling)
    {
        Matrix4x4[] world = new Matrix4x4[bones.Count];
        bool[] done = new bool[bones.Count];
        for (int i = 0; i < bones.Count; i++) Place(bones, scaling, i, world, done, 0);
        return world;
    }

    public static Matrix4x4[] BindWorld(ModelData model) => World([.. model.Skeleton.Select(BoneLocal.Of)], model.Scaling);

    private static Matrix4x4 Place(IReadOnlyList<BoneLocal> bones, BoneScaling scaling, int index, Matrix4x4[] world, bool[] done, int depth)
    {
        if (done[index]) return world[index];
        BoneLocal bone = bones[index];
        Matrix4x4 local = bone.Rotation * Matrix4x4.CreateTranslation(bone.Position);
        if (scaling != BoneScaling.None) local = Matrix4x4.CreateScale(bone.Scale) * local;
        int parent = bone.Parent;
        // The depth guard stops a malformed file whose bones name each other as parents.
        if (parent >= 0 && parent < bones.Count && parent != index && depth < bones.Count)
        {
            Matrix4x4 under = Place(bones, scaling, parent, world, done, depth + 1);
            if (scaling >= BoneScaling.Maya && bone.Compensate) under = Descale(under, bones[parent].Scale);
            local *= under;
        }

        done[index] = true;
        return world[index] = local;
    }

    // Divides the three basis rows of a world matrix by a scale, leaving its translation alone.
    private static Matrix4x4 Descale(Matrix4x4 m, Vector3 scale)
    {
        if (scale == Vector3.One) return m;
        float x = scale.X != 0f ? 1f / scale.X : 0f, y = scale.Y != 0f ? 1f / scale.Y : 0f, z = scale.Z != 0f ? 1f / scale.Z : 0f;
        (m.M11, m.M12, m.M13) = (m.M11 * x, m.M12 * x, m.M13 * x);
        (m.M21, m.M22, m.M23) = (m.M21 * y, m.M22 * y, m.M23 * y);
        (m.M31, m.M32, m.M33) = (m.M31 * z, m.M32 * z, m.M33 * z);
        return m;
    }
}
