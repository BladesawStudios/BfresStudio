using System.Numerics;

namespace BfresStudio;

/// <summary>The vertex data a mesh is reduced by: three floats a position and a normal and two a texture coordinate, and the bone weights where it is skinned.</summary>
/// <remarks><see cref="Normals"/> and <see cref="Uvs"/> may be empty, in which case they weigh nothing.</remarks>
public sealed record SurfaceVertices(float[] Positions, float[] Normals, float[] Uvs, NewSkin? Skin = null)
{
    public int Count => Positions.Length / 3;
}

/// <summary>Triangles seen as a surface: vertices that stand at one place are one point of it, however many ways the mesh states that place.</summary>
/// <remarks>
/// A corner of a triangle names a vertex, and every vertex belongs to a point. Collapsing a point onto a neighbour removes the triangles between the two and moves the rest across, so the surface only
/// ever uses vertices the mesh already has.
/// </remarks>
internal sealed class SurfaceMesh
{
    private readonly int[] _corners;
    private readonly int[] _pointOf;
    private readonly bool[] _removed;
    private readonly List<int>[] _around;

    public SurfaceMesh(SurfaceVertices vertices, uint[] indices)
    {
        Dictionary<Vector3, int> points = [];
        List<Vector3> places = [];
        _pointOf = new int[vertices.Count];
        for (int v = 0; v < _pointOf.Length; v++)
        {
            Vector3 p = new(vertices.Positions[v * 3], vertices.Positions[v * 3 + 1], vertices.Positions[v * 3 + 2]);
            if (!points.TryGetValue(p, out int point))
            {
                points[p] = point = places.Count;
                places.Add(p);
            }

            _pointOf[v] = point;
        }

        Places = [.. places];
        _corners = [.. indices.Take(indices.Length / 3 * 3).Select(i => (int)i)];
        _removed = new bool[_corners.Length / 3];
        _around = [.. Places.Select(_ => new List<int>())];
        for (int t = 0; t < _removed.Length; t++)
        {
            // A triangle with two corners at one point covers nothing, so it is not part of the surface.
            int a = Point(t, 0), b = Point(t, 1), c = Point(t, 2);
            if (a == b || b == c || a == c)
            {
                _removed[t] = true;
                continue;
            }

            Triangles++;
            _around[a].Add(t);
            _around[b].Add(t);
            _around[c].Add(t);
        }
    }

    public Vector3[] Places { get; }

    public int Triangles { get; private set; }

    public int TriangleCount => _removed.Length;

    public bool Removed(int triangle) => _removed[triangle];

    public int Vertex(int triangle, int corner) => _corners[triangle * 3 + corner];

    public int Point(int triangle, int corner) => _pointOf[_corners[triangle * 3 + corner]];

    // The triangles that have the point as a corner.
    public IReadOnlyList<int> Around(int point) => _around[point];

    public int Corner(int triangle, int point) => Point(triangle, 0) == point ? 0 : Point(triangle, 1) == point ? 1 : Point(triangle, 2) == point ? 2 : -1;

    public HashSet<int> Neighbours(int point)
    {
        HashSet<int> found = [];
        foreach (int t in _around[point])
            for (int k = 0; k < 3; k++) found.Add(Point(t, k));
        found.Remove(point);
        return found;
    }

    // Whether the point lies on an edge only one triangle has.
    public bool OnBorder(int point) => Neighbours(point).Any(other => _around[point].Count(t => Corner(t, other) >= 0) == 1);

    // Moves a point onto another: each of its vertices becomes the one given for it, and the triangles that had both points go.
    public void Collapse(int from, int to, IReadOnlyDictionary<int, int> becomes)
    {
        foreach (int t in _around[from].ToArray())
        {
            if (Corner(t, to) >= 0)
            {
                _removed[t] = true;
                Triangles--;
                for (int k = 0; k < 3; k++)
                    if (Point(t, k) != from) _around[Point(t, k)].Remove(t);
                continue;
            }

            int corner = Corner(t, from);
            _corners[t * 3 + corner] = becomes[_corners[t * 3 + corner]];
            _around[to].Add(t);
        }

        _around[from].Clear();
    }

    public uint[] Indices()
    {
        List<uint> kept = new(Triangles * 3);
        for (int t = 0; t < _removed.Length; t++)
            if (!_removed[t]) kept.AddRange([(uint)_corners[t * 3], (uint)_corners[t * 3 + 1], (uint)_corners[t * 3 + 2]]);
        return [.. kept];
    }
}
