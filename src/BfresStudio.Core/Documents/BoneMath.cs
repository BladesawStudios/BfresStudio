using System.Numerics;

namespace BfresStudio;

/// <summary>Bone rotation arithmetic shared by the readers and the editor.</summary>
public static class BoneMath
{
    /// <summary>The angles about X, Y and Z (radians) whose rotations applied in that order make this matrix, as the file's Euler bones compose them (row-vector convention).</summary>
    public static Vector3 EulerXyz(Matrix4x4 m)
    {
        float b = MathF.Asin(Math.Clamp(-m.M13, -1f, 1f));
        if (MathF.Abs(m.M13) < 0.99999f) return new Vector3(MathF.Atan2(m.M23, m.M33), b, MathF.Atan2(m.M12, m.M11));
        return new Vector3(MathF.Atan2(-m.M32, m.M22), b, 0f);
    }
}
