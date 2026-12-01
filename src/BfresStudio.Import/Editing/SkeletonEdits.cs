using System.Numerics;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Model.Skeleton;
using static BfresStudio.Import.DocumentChanges;

namespace BfresStudio.Import;

/// <summary>Replaces a model's skeleton and deletes its bones.</summary>
/// <remarks>A skeleton is only replaced in a model with no objects, and a bone only deleted when nothing hangs from it or is skinned to it.</remarks>
internal sealed class SkeletonEdits(EditedFile edited)
{
    // Every new bone gets its own smooth matrix, so any can be skinned to. Flags and rotation form follow the old skeleton's.
    public FileChange Replace(ModelDocument doc, ReplaceSkeleton e)
    {
        ResModel model = edited.ModelAt(e.Model);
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
                Vector3 r = BoneMath.EulerXyz(Matrix4x4.CreateFromQuaternion(b.Rotation));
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
        return new(doc with { Models = [.. doc.Models.Select((m, i) => i == e.Model ? changed : m)] }, () => model.Skeleton = old, () => model.Skeleton = next);
    }

    public FileChange DeleteBone(ModelDocument doc, DeleteBone e)
    {
        ResModel model = edited.ModelAt(e.Model);
        Skeleton skeleton = model.Skeleton;
        if ((uint)e.Bone >= (uint)skeleton.Bones.Count) throw new InvalidOperationException("That bone is not in the file.");
        Bone bone = skeleton.Bones.Values[e.Bone];
        if (skeleton.Bones.Values.Any(b => b.ParentIndex == e.Bone)) throw new InvalidOperationException("This bone has child bones; delete them first.");
        if (model.Shapes.Values.Any(s => s.BoneIndex == e.Bone)) throw new InvalidOperationException("An object is attached to this bone.");
        if (bone.SmoothMatrixIndex >= 0 || bone.RigidMatrixIndex >= 0) throw new InvalidOperationException("Objects are skinned to this bone.");
        string key = skeleton.Bones.Keys[e.Bone];
        ulong? hash = skeleton.Bones.HashOf(e.Bone);
        ushort[] mirrored = skeleton.MirroredBoneIndices;
        List<ushort> matrices = [.. skeleton.MatrixToBoneList];
        // Told while the lists still match the skeleton. A list of matrices stays as it is.
        Shape[] listing = [.. model.Shapes.Values.Where(s => SkinReader.ListsBones(skeleton, s))];
        Action reapply = () =>
        {
            skeleton.Bones.RemoveAt(e.Bone);
            foreach (Bone other in skeleton.Bones.Values)
            {
                if (other.ParentIndex > e.Bone) other.ParentIndex--;
                if (other.BillboardIndex > e.Bone) other.BillboardIndex--;
            }

            foreach (Shape shape in model.Shapes.Values)
                if (shape.BoneIndex > e.Bone) shape.BoneIndex--;
            foreach (Shape shape in listing) Renumber(shape.SkinBoneIndices, e.Bone + 1, -1);
            for (int i = 0; i < skeleton.MatrixToBoneList.Count; i++)
                if (skeleton.MatrixToBoneList[i] > e.Bone) skeleton.MatrixToBoneList[i]--;
            if (mirrored.Length > 0)
            {
                List<ushort> next = [.. mirrored];
                next.RemoveAt(Math.Min(e.Bone, next.Count - 1));
                for (int i = 0; i < next.Count; i++) next[i] = next[i] == e.Bone ? (ushort)i : next[i] > e.Bone ? (ushort)(next[i] - 1) : next[i];
                skeleton.MirroredBoneIndices = [.. next];
            }
        };
        reapply();
        return new(With(doc, e.Model, m => m with
        {
            Bones = [.. m.Skeleton.Where((_, i) => i != e.Bone).Select(b => b.Parent > e.Bone ? b with { Parent = b.Parent - 1 } : b)],
            Shapes = [.. m.Shapes.Select(s => s with { Bone = s.Bone > e.Bone ? s.Bone - 1 : s.Bone, Skin = Without(s.Skin, e.Bone) })],
        }), () =>
        {
            foreach (Bone other in skeleton.Bones.Values)
            {
                if (other.ParentIndex >= e.Bone) other.ParentIndex++;
                if (other.BillboardIndex >= e.Bone) other.BillboardIndex++;
            }

            foreach (Shape shape in model.Shapes.Values)
                if (shape.BoneIndex >= e.Bone) shape.BoneIndex++;
            foreach (Shape shape in listing) Renumber(shape.SkinBoneIndices, e.Bone, 1);
            skeleton.MatrixToBoneList.Clear();
            skeleton.MatrixToBoneList.AddRange(matrices);
            skeleton.MirroredBoneIndices = mirrored;
            skeleton.Bones.Insert(e.Bone, key, bone, hash);
        }, reapply);
    }

    private static void Renumber(List<ushort> bones, int from, int by)
    {
        for (int i = 0; i < bones.Count; i++)
            if (bones[i] >= from) bones[i] = (ushort)(bones[i] + by);
    }

    // Skin slots count the skeleton's bones, so those past the deleted one move down. Only an unused slot can name the deleted one.
    private static SkinData? Without(SkinData? skin, int bone) =>
        skin is null || skin.Bones.All(b => b < bone) ? skin : skin with { Bones = [.. skin.Bones.Select(b => b > bone ? b - 1 : b == bone ? 0 : b)] };

    // Stored as three rows for column vectors, translation in the fourth column.
    internal static Matrix3x4 InverseOf(Matrix4x4 world)
    {
        if (!Matrix4x4.Invert(world, out Matrix4x4 i)) i = Matrix4x4.Identity;
        return new Matrix3x4(i.M11, i.M21, i.M31, i.M41, i.M12, i.M22, i.M32, i.M42, i.M13, i.M23, i.M33, i.M43);
    }
}
