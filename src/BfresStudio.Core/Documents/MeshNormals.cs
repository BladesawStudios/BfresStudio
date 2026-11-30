using System.Numerics;

namespace BfresStudio;

/// <summary>Makes the normals of a mesh from its triangles, for a file that has none.</summary>
/// <remarks>Each vertex takes the sum of its triangles' normals, weighted by their areas. Vertices given the same number as shared take the sum of all of theirs, which smooths over a seam between them.</remarks>
public static class MeshNormals
{
    public static Vector3[] From(IReadOnlyList<Vector3> positions, IReadOnlyList<uint> indices, IReadOnlyList<int>? shared)
    {
        Vector3[] sum = new Vector3[positions.Count];
        for (int t = 0; t + 2 < indices.Count; t += 3)
        {
            int a = (int)indices[t], b = (int)indices[t + 1], c = (int)indices[t + 2];
            Vector3 face = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            sum[a] += face;
            sum[b] += face;
            sum[c] += face;
        }

        if (shared is not null)
        {
            Dictionary<int, Vector3> together = [];
            for (int v = 0; v < sum.Length; v++) together[shared[v]] = together.GetValueOrDefault(shared[v]) + sum[v];
            for (int v = 0; v < sum.Length; v++) sum[v] = together[shared[v]];
        }

        return [.. sum.Select(n => n.LengthSquared() > 0 ? Vector3.Normalize(n) : Vector3.UnitY)];
    }
}
