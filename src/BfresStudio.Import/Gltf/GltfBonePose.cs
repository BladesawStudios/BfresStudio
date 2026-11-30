using System.Numerics;

namespace BfresStudio.Import;

/// <summary>Turns a bone's transform as the game takes it into one glTF takes the same way, and back.</summary>
/// <remarks>
/// glTF has no segment scale compensation: a child is always stretched by its parent's scale. A bone that compensates is therefore written with its scale and position divided by that scale, and read back
/// multiplied by it, which is exact while the parent's scale is the same on all three axes. A skeleton whose scaling is none has no scales to write.
/// </remarks>
internal static class GltfBonePose
{
    public static bool Compensates(ModelData model, BonePose pose, int parent) =>
        model.Scaling >= BoneScaling.Maya && pose.Compensate && parent >= 0 && parent < model.Skeleton.Count;

    // The bone's glTF transform. parentScale is the parent's own scale where the bone compensates for it, and one otherwise.
    public static (Vector3 Scale, Quaternion Rotation, Vector3 Position) ToGltf(ModelData model, BonePose pose, Vector3 parentScale) =>
        (model.Scaling == BoneScaling.None ? Vector3.One : Divide(pose.Scale, parentScale), pose.Rotation.Quaternion, Divide(pose.Position, parentScale));

    // True where every axis of a parent's scale is the same, so that what compensates for it can be written exactly.
    public static bool Uniform(Vector3 scale) => MathF.Abs(scale.X - scale.Y) < 1e-4f && MathF.Abs(scale.Y - scale.Z) < 1e-4f;

    // A scale of zero leaves the number as it is: what hangs below is flat either way.
    private static Vector3 Divide(Vector3 value, Vector3 by) =>
        new(by.X == 0f ? value.X : value.X / by.X, by.Y == 0f ? value.Y : value.Y / by.Y, by.Z == 0f ? value.Z : value.Z / by.Z);

    public static Vector3 Multiply(Vector3 value, Vector3 by) =>
        new(by.X == 0f ? value.X : value.X * by.X, by.Y == 0f ? value.Y : value.Y * by.Y, by.Z == 0f ? value.Z : value.Z * by.Z);

    // A bone's place within its parent as a matrix, from a glTF transform.
    public static Matrix4x4 Matrix(Vector3 scale, Quaternion rotation, Vector3 position) =>
        Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(position);
}
