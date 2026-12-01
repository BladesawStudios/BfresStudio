using System.Numerics;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Model.Skeleton;

namespace BfresStudio.Import;

/// <summary>Reads which bones the vertices of a BFRES shape ride.</summary>
/// <remarks>
/// A shape's skin list holds either bones themselves, as the game's newer files do, or matrices of the palette that the skeleton maps to bones; a vertex's blend index is read by whichever it is. A bone
/// that cannot be told is given no weight.
/// </remarks>
internal static class SkinReader
{
    // Smooth skin lists up to four slots per vertex, rigid one, and unskinned shapes follow their bone.
    public static SkinData? Skin(ResModel model, Shape shape, VertexBuffer buffer, int count, ShapeReader.Attribute? index, ShapeReader.Attribute? weight)
    {
        int bones = model.Skeleton.Bones.Count;
        if (bones == 0) return null;
        int Bone(int slot) => BoneOfVertexIndex(model.Skeleton, shape, slot);

        int influences = Math.Clamp((int)shape.VertexSkinCount, 1, 4);
        int[] indices = new int[count * influences];
        float[] weights = new float[count * influences];
        Span<uint> words = stackalloc uint[4];
        for (int v = 0; v < count; v++)
        {
            if (shape.VertexSkinCount == 0 || index is not { } i)
            {
                // Without per-vertex indices, a rigid shape follows its first listed bone.
                int ridden = shape.VertexSkinCount == 1 ? FirstBone(model.Skeleton, shape) : -1;
                indices[v * influences] = ridden >= 0 ? ridden : Math.Clamp(shape.BoneIndex, 0, bones - 1);
                weights[v * influences] = 1f;
                continue;
            }

            i.Read(v, words);
            uint[] slots = [words[0], words[1], words[2], words[3]];
            float[] w = [1f, 0f, 0f, 0f];
            if (shape.VertexSkinCount > 1 && weight is { } wa)
            {
                wa.Read(v, words);
                for (int k = 0; k < 4; k++) { float f = BitConverter.UInt32BitsToSingle(words[k]); w[k] = float.IsFinite(f) ? f : 0f; }
            }

            for (int k = 0; k < influences; k++)
            {
                int bone = Bone((int)slots[k]);
                indices[v * influences + k] = Math.Max(bone, 0);
                weights[v * influences + k] = bone < 0 ? 0f : w[k];
            }
        }

        return new SkinData(influences, indices, weights);
    }

    // Rigid indices name skin list slots mapping to matrices, then bones; direct bone indices are read as such.
    public static Matrix4x4? RigidMatrix(Skeleton skeleton, Shape shape, int vertexIndex, Matrix4x4[] world)
    {
        int bone = vertexIndex < 0 ? FirstBone(skeleton, shape) : BoneOfVertexIndex(skeleton, shape, vertexIndex);
        return bone >= 0 && bone < world.Length ? world[bone] : null;
    }

    // Newer files list bones directly in the skin list; others list palette matrices.
    internal static bool ListsBones(Skeleton skeleton, Shape shape) =>
        shape.SkinBoneIndices.Count > 0 && shape.SkinBoneIndices.All(v => v < skeleton.Bones.Count && (skeleton.Bones.Values[v].SmoothMatrixIndex >= 0 || skeleton.Bones.Values[v].RigidMatrixIndex >= 0));

    // Skin lists of bones make the index a palette matrix; lists of matrices make it a slot.
    private static int BoneOfVertexIndex(Skeleton skeleton, Shape shape, int index)
    {
        int bones = skeleton.Bones.Count, matrices = skeleton.MatrixToBoneList.Count;
        int bone;
        if (ListsBones(skeleton, shape)) bone = index >= 0 && index < matrices ? skeleton.MatrixToBoneList[index] : -1;
        else if (index < 0 || index >= shape.SkinBoneIndices.Count) bone = -1;
        else
        {
            int matrix = shape.SkinBoneIndices[index];
            bone = matrix < matrices ? skeleton.MatrixToBoneList[matrix] : matrix;
        }

        return bone >= 0 && bone < bones ? bone : -1;
    }

    private static int FirstBone(Skeleton skeleton, Shape shape)
    {
        if (shape.SkinBoneIndices.Count == 0) return -1;
        if (ListsBones(skeleton, shape)) return shape.SkinBoneIndices[0];
        return BoneOfVertexIndex(skeleton, shape, 0);
    }
}
