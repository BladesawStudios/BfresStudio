using System.Numerics;

namespace BfresStudio.Fbx;

/// <summary>Reads the skin of a geometry: the bones that pull on each control point and how hard, and the matrix the mesh was bound at.</summary>
/// <remarks>
/// A geometry has a skin deformer, the skin has a cluster for each bone, and a cluster lists the control points the bone pulls on with a weight for each. The cluster's Transform is the mesh's world
/// matrix at the time of binding, which is the space the weights were made in, so the vertices are taken through it. A cluster whose bone is not in the skeleton (it was left out) is ignored.
/// </remarks>
internal sealed class FbxSkinReader(FbxScene scene, FbxSkeletonBuilder.Result skeleton)
{
    public (Matrix4x4? Bind, Dictionary<int, List<(int Bone, float Weight)>> Weights) Read(FbxObject geometry)
    {
        Matrix4x4? bind = null;
        Dictionary<int, List<(int Bone, float Weight)>> weights = [];
        foreach (FbxObject skin in scene.ChildrenOf(geometry.Id, "Deformer").Where(d => d.Type == "Skin"))
            foreach (FbxObject cluster in scene.ChildrenOf(skin.Id, "Deformer").Where(d => d.Type == "Cluster"))
            {
                if (scene.ChildrenOf(cluster.Id, "Model").FirstOrDefault() is not { } link || !skeleton.IndexOf.TryGetValue(link.Id, out int bone)) continue;

                if (bind is null && cluster.Node.Child("Transform")?.Doubles() is { Length: 16 } m) bind = FbxSkeletonBuilder.ToMatrix(m);

                int[] points = cluster.Node.Child("Indexes")?.Ints() ?? [];
                double[] values = cluster.Node.Child("Weights")?.Doubles() ?? [];
                for (int i = 0; i < Math.Min(points.Length, values.Length); i++)
                {
                    if (values[i] <= 0) continue;
                    if (!weights.TryGetValue(points[i], out List<(int, float)>? list)) weights[points[i]] = list = [];
                    list.Add((bone, (float)values[i]));
                }
            }
        return (bind, weights);
    }
}
