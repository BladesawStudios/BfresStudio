using System.Numerics;

namespace BfresStudio;

/// <summary>A bone's rotation in the form its file holds it: a quaternion, or angles about X, Y and Z in radians.</summary>
/// <remarks>Angles are applied about X, then Y, then Z. The default value is no rotation.</remarks>
public readonly record struct BoneRotation(Vector4 Value, bool IsQuaternion)
{
    public static BoneRotation Euler(Vector3 radians) => new(new Vector4(radians, 0f), false);

    public static BoneRotation Of(Quaternion rotation) => new(new Vector4(rotation.X, rotation.Y, rotation.Z, rotation.W), true);

    public Quaternion Quaternion
    {
        get
        {
            if (!IsQuaternion) return Quaternion.CreateFromRotationMatrix(Matrix);
            Quaternion q = new(Value.X, Value.Y, Value.Z, Value.W);
            return q.LengthSquared() > 0f ? Quaternion.Normalize(q) : Quaternion.Identity;
        }
    }

    // Composing the angles as quaternions would apply them the other way round, so their matrices are composed.
    public Matrix4x4 Matrix => IsQuaternion
        ? Matrix4x4.CreateFromQuaternion(Quaternion)
        : Matrix4x4.CreateRotationX(Value.X) * Matrix4x4.CreateRotationY(Value.Y) * Matrix4x4.CreateRotationZ(Value.Z);

    public Vector3 Radians => IsQuaternion ? BoneMath.EulerXyz(Matrix) : new Vector3(Value.X, Value.Y, Value.Z);

    public Vector3 Degrees => Radians * (180f / MathF.PI);

    public BoneRotation As(bool quaternion) => quaternion == IsQuaternion ? this : quaternion ? Of(Quaternion) : Euler(Radians);
}
