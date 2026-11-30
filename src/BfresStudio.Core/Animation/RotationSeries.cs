using System.Numerics;

namespace BfresStudio;

/// <summary>Turns rotations given frame by frame into numbers that run on smoothly, as curves need them.</summary>
/// <remarks>
/// One rotation can be written many ways: a quaternion or its negative, and angles about X, Y and Z give or take full turns, or turned over through the middle one. Each is written the way nearest the
/// one before it.
/// </remarks>
public static class RotationSeries
{
    public static Quaternion Near(Quaternion rotation, Quaternion before) => Quaternion.Dot(rotation, before) < 0f ? Quaternion.Negate(rotation) : rotation;

    // The angles about X, Y and Z, in radians, nearest those given.
    public static Vector3 Near(Quaternion rotation, Vector3 before)
    {
        Matrix4x4 matrix = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(rotation));
        float middle = MathF.Sqrt(matrix.M11 * matrix.M11 + matrix.M12 * matrix.M12), about = MathF.Atan2(matrix.M12, matrix.M11);
        // With the middle angle near a quarter turn the other two matter almost only together, so the one about Z stays as it was where that changes nothing.
        if (middle < 0.01f && middle * MathF.Abs(MathF.IEEERemainder(about - before.Z, MathF.PI)) < 2e-5f) return Solved(matrix, before.Z, before);
        Vector3 one = Solved(matrix, about, before), other = Solved(matrix, about + MathF.PI, before);
        return Apart(one, before) <= Apart(other, before) ? one : other;
    }

    // The angles with the one given about Z, the other two making up what is left of the rotation with that one taken off.
    private static Vector3 Solved(Matrix4x4 matrix, float z, Vector3 before)
    {
        Matrix4x4 left = matrix * Matrix4x4.CreateRotationZ(-z);
        return Unwound(new Vector3(MathF.Atan2(-left.M32, left.M22), MathF.Atan2(-left.M13, left.M11), z), before);
    }

    private static float Apart(Vector3 a, Vector3 b) => MathF.Abs(a.X - b.X) + MathF.Abs(a.Y - b.Y) + MathF.Abs(a.Z - b.Z);

    private static Vector3 Unwound(Vector3 angles, Vector3 before)
    {
        static float Turn(float angle, float near) => angle + MathF.Tau * MathF.Round((near - angle) / MathF.Tau);
        return new Vector3(Turn(angles.X, before.X), Turn(angles.Y, before.Y), Turn(angles.Z, before.Z));
    }
}
