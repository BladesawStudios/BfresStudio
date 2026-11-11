using System.Numerics;
using BfresSharp.Model;
using BfresSharp.Model.Skeleton;

namespace BfresStudio.Import;

// Replacing a model's skeleton.
public sealed partial class BfresEditor
{
    // Every new bone gets a smooth matrix of its own (the bone's inverse bind pose), so any bone can be skinned to. The bone flags and rotation form follow the old skeleton's, so the game reads the new bones as it read the old.
    private (ModelDocument, Action, Action) ReplaceSkeletonOf(ModelDocument doc, ReplaceSkeleton e)
    {
        ResModel model = ModelAt(e.Model);
        if (model.Shapes.Count > 0) throw new InvalidOperationException("The model's objects point at its bones; delete them before replacing the skeleton.");
        if (e.Bones.Count == 0) throw new InvalidOperationException("The new skeleton has no bones.");
        if (e.Bones.Count > short.MaxValue) throw new InvalidOperationException("That is too many bones.");
        Skeleton old = model.Skeleton;
        bool euler = old.Bones.Count == 0 || old.Bones.Values[0].FlagsRotation == BoneFlagsRotation.EulerXYZ;
        Skeleton next = new() { RawFlags = old.RawFlags };
        if (old.Bones.Count == 0) next.FlagsRotation = SkeletonFlagsRotation.EulerXYZ;
        HashSet<string> names = [];
        for (int i = 0; i < e.Bones.Count; i++)
        {
            NewBone b = e.Bones[i];
            if (b.Parent >= i) throw new InvalidOperationException($"{b.Name} comes before its parent.");
            string name = b.Name, stem = b.Name.Length == 0 ? "Bone" : b.Name;
            for (int n = 1; !names.Add(name); n++) name = $"{stem}_{n}";
            Bone bone = new()
            {
                Name = name,
                ParentIndex = (short)b.Parent,
                Scale = b.Scale,
                Position = b.Position,
                SmoothMatrixIndex = (short)i,
                RigidMatrixIndex = -1,
                BillboardIndex = -1,
                Visible = true,
            };
            if (euler)
            {
                bone.FlagsRotation = BoneFlagsRotation.EulerXYZ;
                Vector3 r = EulerXyz(Matrix4x4.CreateFromQuaternion(b.Rotation));
                bone.Rotation = new Vector4(r, 0f);
            }
            else
            {
                bone.FlagsRotation = BoneFlagsRotation.Quaternion;
                bone.Rotation = new Vector4(b.Rotation.X, b.Rotation.Y, b.Rotation.Z, b.Rotation.W);
            }

            next.Bones.Add(name, bone);
            next.MatrixToBoneList.Add((ushort)i);
            next.InverseModelMatrices.Add(InverseOf(b.BindWorld));
        }

        model.Skeleton = next;
        Matrix4x4[] world = BfresImporter.WorldMatrices(next);
        ModelData data = doc.Models[e.Model];
        ModelData changed = data with { Bones = BfresImporter.Bones(next, world) };
        return (doc with { Models = [.. doc.Models.Select((m, i) => i == e.Model ? changed : m)] }, () => model.Skeleton = old, () => model.Skeleton = next);
    }

    // A bone's inverse bind pose as the file stores it: three rows of a matrix that is applied to a column vector, the translation in the fourth column.
    internal static Matrix3x4 InverseOf(Matrix4x4 world)
    {
        if (!Matrix4x4.Invert(world, out Matrix4x4 i)) i = Matrix4x4.Identity;
        return new Matrix3x4(i.M11, i.M21, i.M31, i.M41, i.M12, i.M22, i.M32, i.M42, i.M13, i.M23, i.M33, i.M43);
    }

    // The angles about X, Y and Z (radians) whose rotations applied in that order make this matrix, as the file's Euler bones compose them.
    internal static Vector3 EulerXyz(Matrix4x4 m)
    {
        float b = MathF.Asin(Math.Clamp(-m.M13, -1f, 1f));
        if (MathF.Abs(m.M13) < 0.99999f) return new Vector3(MathF.Atan2(m.M23, m.M33), b, MathF.Atan2(m.M12, m.M11));
        return new Vector3(MathF.Atan2(-m.M32, m.M22), b, 0f);
    }
}
