using System.Numerics;
using BfresSharp.Model.Skeleton;

namespace BfresStudio.Import;

/// <summary>How an object added to a model follows its skeleton: the matrices its vertices name, their weights, the bones those belong to and the space its vertices are kept in.</summary>
/// <remarks>
/// A smoothly skinned object names four of the skeleton's smooth matrices a vertex, with a byte weight for each, and keeps its vertices in the model's space. One whose every vertex rides a single bone
/// with a matrix of its own names that matrix and keeps the vertex in that bone's space, as the games' own files do, and so does an object that is not skinned with the one bone that carries it.
/// </remarks>
internal sealed record ShapeSkin(float[] Positions, float[] Normals, ushort[]? Matrices, byte[]? Weights, int Influences, IReadOnlyList<ushort> Followed)
{
    public static ShapeSkin Of(NewShape source, float[] normals, Skeleton skeleton, Matrix4x4[] world, Dictionary<string, int> boneOf, Dictionary<int, int> matrixOfBone, int rigidBone)
    {
        int count = source.Positions.Length / 3;
        if (source.Skin is { } given && Riding(given, count, skeleton, boneOf) is { } ridden)
        {
            (float[] places, float[] turns) = Within(source.Positions, normals, v => world[skeleton.MatrixToBoneList[ridden[v]]]);
            return new ShapeSkin(places, turns, ridden, null, 1, [.. ridden.Select(m => skeleton.MatrixToBoneList[m]).Distinct().Order()]);
        }

        if (source.Skin is { } skin && matrixOfBone.Count > 0) return Smooth(source.Positions, normals, skin, skeleton, boneOf, matrixOfBone, rigidBone);
        (float[] positions, float[] directions) = Within(source.Positions, normals, _ => world[rigidBone]);
        return new ShapeSkin(positions, directions, null, null, 0, []);
    }

    // Each vertex's weights are put on the bones of the model that are skinned to (those with a smooth matrix), merged, cut to the four strongest and made to add up to one. As in the games' own files, a
    // vertex names the matrices it follows by their places among the skeleton's.
    private static ShapeSkin Smooth(float[] positions, float[] normals, NewSkin skin, Skeleton skeleton, Dictionary<string, int> boneOf, Dictionary<int, int> matrixOfBone, int rigidBone)
    {
        int count = positions.Length / 3;
        int[] boneMatrix = [.. skin.BoneNames.Select(name => MatrixFor(name, skeleton, boneOf, matrixOfBone))];
        int fallback = MatrixFor(skeleton.Bones.Keys[rigidBone], skeleton, boneOf, matrixOfBone);
        if (fallback < 0) fallback = matrixOfBone.Values.Min();
        ushort[] matrices = new ushort[count * 4];
        byte[] weights = new byte[count * 4];
        SortedSet<ushort> followed = [];
        int influences = 0;
        for (int v = 0; v < count; v++)
        {
            Dictionary<int, float> mine = [];
            for (int k = 0; k < skin.Influences; k++)
            {
                float w = skin.Weights[v * skin.Influences + k];
                int bone = skin.Bones[v * skin.Influences + k];
                if (w <= 0f || (uint)bone >= (uint)boneMatrix.Length || boneMatrix[bone] < 0) continue;
                mine[boneMatrix[bone]] = mine.GetValueOrDefault(boneMatrix[bone]) + w;
            }

            if (mine.Count == 0) mine[fallback] = 1f;
            var top = mine.OrderByDescending(p => p.Value).ThenBy(p => p.Key).Take(4).ToArray();
            float sum = top.Sum(p => p.Value);
            int left = 255;
            for (int k = 0; k < top.Length; k++)
            {
                followed.Add(skeleton.MatrixToBoneList[top[k].Key]);
                int weight = k == top.Length - 1 ? left : (int)MathF.Round(top[k].Value / sum * 255f);
                weight = Math.Clamp(weight, 0, left);
                left -= weight;
                matrices[v * 4 + k] = (ushort)top[k].Key;
                weights[v * 4 + k] = (byte)weight;
            }

            influences = Math.Max(influences, top.Length);
        }

        return new ShapeSkin(positions, normals, matrices, weights, Math.Max(influences, Math.Clamp(skin.Influences, 2, 4)), [.. followed]);
    }

    // For a skin that hangs every vertex wholly on one bone, each with a matrix for what rides it, those matrices by vertex; null for any other skin.
    private static ushort[]? Riding(NewSkin skin, int count, Skeleton skeleton, Dictionary<string, int> boneOf)
    {
        if (skin.Influences != 1 || skin.Weights.Length < count) return null;
        ushort[] matrices = new ushort[count];
        for (int v = 0; v < count; v++)
        {
            int named = skin.Bones[v];
            if (skin.Weights[v] <= 0f || (uint)named >= (uint)skin.BoneNames.Count || !boneOf.TryGetValue(skin.BoneNames[named], out int bone)) return null;
            int matrix = skeleton.Bones.Values[bone].RigidMatrixIndex;
            if (matrix < 0 || matrix >= skeleton.MatrixToBoneList.Count) return null;
            matrices[v] = (ushort)matrix;
        }

        return matrices;
    }

    // Positions and normals of the model's space in the space of the bone that carries each vertex.
    private static (float[], float[]) Within(float[] positions, float[] normals, Func<int, Matrix4x4> carrier)
    {
        int count = positions.Length / 3;
        float[] places = new float[count * 3], turns = [.. normals];
        for (int v = 0; v < count; v++)
        {
            if (!Matrix4x4.Invert(carrier(v), out Matrix4x4 inverse)) inverse = Matrix4x4.Identity;
            Vector3 p = Vector3.Transform(new Vector3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]), inverse);
            Vector3 n = Vector3.TransformNormal(new Vector3(turns[v * 3], turns[v * 3 + 1], turns[v * 3 + 2]), inverse);
            if (n != Vector3.Zero) n = Vector3.Normalize(n);
            (places[v * 3], places[v * 3 + 1], places[v * 3 + 2]) = (p.X, p.Y, p.Z);
            (turns[v * 3], turns[v * 3 + 1], turns[v * 3 + 2]) = (n.X, n.Y, n.Z);
        }

        return (places, turns);
    }

    // The smooth matrix of the named bone, or of the nearest bone above it that has one; -1 when the skeleton has no bone of that name.
    private static int MatrixFor(string name, Skeleton skeleton, Dictionary<string, int> boneOf, Dictionary<int, int> matrixOfBone)
    {
        if (!boneOf.TryGetValue(name, out int bone)) return -1;
        for (int guard = 0; bone >= 0 && guard <= skeleton.Bones.Count; guard++)
        {
            if (matrixOfBone.TryGetValue(bone, out int matrix)) return matrix;
            bone = skeleton.Bones.Values[bone].ParentIndex;
        }

        return -1;
    }
}
