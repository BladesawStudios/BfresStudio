namespace BfresStudio;

/// <summary>Draws a mesh with fewer triangles, out of the vertices it already has.</summary>
/// <remarks>
/// Points of the surface are moved onto neighbours one at a time, the move that costs least first, until the count asked for is reached. The result keeps at least one triangle, may keep more than
/// asked where every further move would turn a triangle over, and is the same for the same input.
/// </remarks>
public static class MeshSimplifier
{
    public static uint[] Reduce(SurfaceVertices vertices, uint[] indices, int triangles)
    {
        if (indices.Any(i => i >= vertices.Count)) throw new ArgumentException("A triangle names a vertex the mesh does not have.", nameof(indices));
        SurfaceMesh mesh = new(vertices, indices);
        // A mesh made only of triangles that cover nothing has nothing to reduce.
        if (mesh.Triangles == 0) return indices;
        int wanted = Math.Max(triangles, 1);
        if (mesh.Triangles > wanted) Collapse(mesh, new CollapseRules(mesh, vertices), wanted);
        return mesh.Indices();
    }

    private static void Collapse(SurfaceMesh mesh, CollapseRules rules, int wanted)
    {
        // A move waits with how often each of its points had changed when it was offered, and is dropped if either has since.
        int[] changed = new int[mesh.Places.Length];
        PriorityQueue<(int From, int To, int Before, int After), (double, int, int)> queue = new();
        void Offer(int from, int to) => queue.Enqueue((from, to, changed[from], changed[to]), (rules.Cost(from, to), from, to));
        for (int p = 0; p < mesh.Places.Length; p++)
            foreach (int other in mesh.Neighbours(p)) Offer(p, other);

        while (mesh.Triangles > wanted && queue.TryDequeue(out var move, out var priority))
        {
            (int from, int to) = (move.From, move.To);
            if (changed[from] != move.Before || changed[to] != move.After || rules.Allowed(from, to, out double penalty) is not { } becomes) continue;
            // A move's penalty is only worked out when it comes to the front, and the surface around it may have changed while it waited. One that costs more than it waited with waits again.
            double owed = rules.Cost(from, to) + penalty;
            if (owed > priority.Item1)
            {
                queue.Enqueue(move, (owed, from, to));
                continue;
            }

            HashSet<int> touched = mesh.Neighbours(from);
            rules.Merge(from, to);
            mesh.Collapse(from, to, becomes);
            changed[from]++;
            changed[to]++;
            // Moves next to this one may be allowed now where they were not, so all of them are offered again.
            touched.Add(to);
            foreach (int point in touched)
                foreach (int other in mesh.Neighbours(point))
                {
                    Offer(point, other);
                    if (!touched.Contains(other)) Offer(other, point);
                }
        }
    }
}
