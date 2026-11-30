namespace BfresStudio;

/// <summary>The bones that pull on a mesh's vertices, laid out as an <see cref="ImportedMesh"/> holds them.</summary>
/// <remarks>
/// Each vertex keeps its strongest bones, with weights that add up to one, in as many slots as the busiest vertex needs. A mesh every vertex of which is weighted wholly to one bone is not skinned at
/// all: it rides that bone. A mesh that is not skinned rides the bone it hangs from, or none.
/// </remarks>
public sealed record ImportedSkin(int Influences, int[] Bones, float[] Weights, int RigidBone)
{
    // vertices gives each vertex's bones and their weights, and is null for a mesh the file does not skin. hangs is the bone the mesh hangs from, or -1.
    public static ImportedSkin Of(IReadOnlyList<IReadOnlyList<(int Bone, float Weight)>>? vertices, int maxInfluences, int hangs)
    {
        if (vertices is null) return new ImportedSkin(0, [], [], hangs);
        int influences = Math.Clamp(vertices.Count == 0 ? 0 : vertices.Max(v => v.Count), 1, maxInfluences);
        int[] bones = new int[vertices.Count * influences];
        float[] weights = new float[vertices.Count * influences];
        for (int v = 0; v < vertices.Count; v++)
        {
            (int Bone, float Weight)[] top = [.. vertices[v].OrderByDescending(w => w.Weight).Take(influences)];
            float sum = top.Sum(w => w.Weight);
            for (int k = 0; k < top.Length; k++)
            {
                bones[v * influences + k] = top[k].Bone;
                weights[v * influences + k] = sum > 0 ? top[k].Weight / sum : 0;
            }
        }

        int[] used = [.. bones.Where((_, i) => weights[i] > 0.001f).Distinct()];
        return influences == 1 && used.Length == 1 ? new ImportedSkin(0, [], [], used[0]) : new ImportedSkin(influences, bones, weights, -1);
    }
}
