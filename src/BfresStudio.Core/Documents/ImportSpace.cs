using System.Numerics;

namespace BfresStudio;

/// <summary>What turns a model file's own space into the game's: a turn of its directions and a factor from its units to metres.</summary>
/// <remarks>Matrices are row-vector. The turn may mirror the space, which <see cref="Flips"/> says, since that reverses which side of a triangle is its front.</remarks>
public sealed class ImportSpace(Matrix4x4 rotation, float scale)
{
    // A mirrored space reverses triangle winding.
    public bool Flips => Determinant(rotation) < 0;

    public Matrix4x4 ToGame(Matrix4x4 world)
    {
        Matrix4x4 m = world * rotation;
        m.M41 *= scale;
        m.M42 *= scale;
        m.M43 *= scale;
        return m;
    }

    public Vector3 PointToGame(Vector3 p) => Vector3.TransformNormal(p, rotation) * scale;

    public Vector3 DirectionToGame(Vector3 d) => Vector3.TransformNormal(d, rotation);

    // Negative when the matrix mirrors.
    public static float Determinant(Matrix4x4 m) =>
        Vector3.Dot(Vector3.Cross(new Vector3(m.M11, m.M12, m.M13), new Vector3(m.M21, m.M22, m.M23)), new Vector3(m.M31, m.M32, m.M33));

    // Normals take the inverse transpose. The result is not unit length.
    public static Vector3 CarryNormal(Vector3 normal, Matrix4x4 inverse) => new(
        Vector3.Dot(normal, new Vector3(inverse.M11, inverse.M12, inverse.M13)),
        Vector3.Dot(normal, new Vector3(inverse.M21, inverse.M22, inverse.M23)),
        Vector3.Dot(normal, new Vector3(inverse.M31, inverse.M32, inverse.M33)));
}
