using System.Numerics;

namespace BfresStudio;

/// <summary>Says whether a point of a surface may be moved onto a neighbour, and what that costs in shape.</summary>
/// <remarks>
/// The cost is how far the neighbour lies from the planes of the triangles and open edges both points stand for, with something more for long edges, thin triangles, and vertices whose normals or
/// bone weights differ from those they take the place of. It costs more again to take away the last triangle of a separate piece, to give a vertex another's texture coordinates where no triangle says
/// which, to move an open edge off itself or to pinch the surface. A move that would turn a triangle over is never allowed.
/// </remarks>
internal sealed class CollapseRules
{
    // How much more an open edge or a seam resists moving than the surface itself.
    private const double EdgeWeight = 10;
    // The least cosine between the way a triangle faced and the way it faces after a move.
    private const float Turned = 0.2f;
    private const double LengthWeight = 1e-3, ThinWeight = 1e-2, NormalWeight = 0.05, SkinWeight = 0.5, PieceWeight = 10;
    private const double SeamWeight = 1, BorderWeight = 1, PinchWeight = 1;

    private readonly SurfaceMesh _mesh;
    private readonly SurfaceVertices _vertices;
    private readonly Quadric[] _quadrics;
    private readonly SurfacePieces _pieces;

    public CollapseRules(SurfaceMesh mesh, SurfaceVertices vertices)
    {
        (_mesh, _vertices) = (mesh, vertices);
        _quadrics = new Quadric[mesh.Places.Length];
        _pieces = new SurfacePieces(mesh);
        for (int t = 0; t < mesh.TriangleCount; t++)
            if (!mesh.Removed(t)) Take(t);
    }

    // Takes note of a move that is about to be made: the point moved onto stands for both from then on.
    public void Merge(int from, int to)
    {
        _quadrics[to].Add(_quadrics[from]);
        _pieces.Lose(from, _mesh.Around(from).Count(t => _mesh.Corner(t, to) >= 0));
    }

    public double Cost(int from, int to)
    {
        Vector3 at = _mesh.Places[to];
        double length = Vector3.DistanceSquared(_mesh.Places[from], at), squared = length * length;
        float thinnest = 1f;
        int between = 0;
        foreach (int t in _mesh.Around(from))
        {
            if (_mesh.Corner(t, to) >= 0)
            {
                between++;
                continue;
            }

            (Vector3 a, Vector3 b, Vector3 c) = Moved(t, from, at);
            float sides = Vector3.DistanceSquared(a, b) + Vector3.DistanceSquared(b, c) + Vector3.DistanceSquared(c, a);
            if (sides > 0) thinnest = Math.Min(thinnest, 3.4641016f * Vector3.Cross(b - a, c - a).Length() / sides);
        }

        return _quadrics[from].At(at) + _quadrics[to].At(at) + squared * (LengthWeight + ThinWeight * (1 - thinnest)) + PieceWeight * _pieces.Cost(from, between);
    }

    // The vertex each vertex of the moving point becomes, or null where the move is not allowed. The penalty is what the move costs beyond how far it moves the surface.
    public Dictionary<int, int>? Allowed(int from, int to, out double penalty)
    {
        penalty = 0;
        int[] between = [.. _mesh.Around(from).Where(t => _mesh.Corner(t, to) >= 0)];
        if (between.Length == 0 || between.Length >= _mesh.Triangles) return null;
        double length = Vector3.DistanceSquared(_mesh.Places[from], _mesh.Places[to]), squared = length * length, seams = 0;
        Dictionary<int, int> becomes = [];
        foreach (int t in between) becomes.TryAdd(_mesh.Vertex(t, _mesh.Corner(t, from)), _mesh.Vertex(t, _mesh.Corner(t, to)));
        foreach (int t in _mesh.Around(from))
        {
            if (_mesh.Corner(t, to) >= 0) continue;
            if (Turns(t, from, _mesh.Places[to])) return null;
            int vertex = _mesh.Vertex(t, _mesh.Corner(t, from));
            if (becomes.ContainsKey(vertex)) continue;
            int taken = Nearest(vertex, to);
            becomes[vertex] = taken;
            seams += SeamWeight * (1 + Apart(vertex, taken));
        }

        if (between.Length != 1 && _mesh.OnBorder(from)) penalty += BorderWeight * squared;
        if (_mesh.Neighbours(from).Count(_mesh.Neighbours(to).Contains) > between.Length) penalty += PinchWeight * squared;
        penalty += seams * squared + Difference(length, becomes);
        return becomes;
    }

    // What a move costs in the way the surface is lit and bent: nothing where the vertices taken over are alike.
    private double Difference(double length, IReadOnlyDictionary<int, int> becomes)
    {
        double most = 0;
        foreach (var (was, now) in becomes) most = Math.Max(most, NormalWeight * Bend(was, now) + SkinWeight * Pull(was, now));
        return most * length * length;
    }

    private void Take(int t)
    {
        Vector3 a = _mesh.Places[_mesh.Point(t, 0)], b = _mesh.Places[_mesh.Point(t, 1)], c = _mesh.Places[_mesh.Point(t, 2)];
        Vector3 cross = Vector3.Cross(b - a, c - a);
        float area = cross.Length();
        if (area <= 0) return;
        Vector3 normal = cross / area;
        Quadric face = Quadric.Plane(normal, a, area / 2);
        for (int k = 0; k < 3; k++)
        {
            _quadrics[_mesh.Point(t, k)].Add(face);
            if (!Edge(t, k)) continue;
            int p = _mesh.Point(t, k), q = _mesh.Point(t, (k + 1) % 3);
            Vector3 along = _mesh.Places[q] - _mesh.Places[p], across = Vector3.Cross(along, normal);
            if (across.LengthSquared() <= 0) continue;
            Quadric wall = Quadric.Plane(Vector3.Normalize(across), _mesh.Places[p], EdgeWeight * along.LengthSquared());
            _quadrics[p].Add(wall);
            _quadrics[q].Add(wall);
        }
    }

    // Whether the edge from a corner to the next is open, or a seam where the triangle across it names other vertices.
    private bool Edge(int t, int corner)
    {
        int next = (corner + 1) % 3, p = _mesh.Point(t, corner), q = _mesh.Point(t, next);
        foreach (int other in _mesh.Around(p))
        {
            if (other == t || _mesh.Corner(other, q) is not (>= 0 and var at)) continue;
            return _mesh.Vertex(other, _mesh.Corner(other, p)) != _mesh.Vertex(t, corner) || _mesh.Vertex(other, at) != _mesh.Vertex(t, next);
        }

        return true;
    }

    private (Vector3, Vector3, Vector3) Moved(int t, int from, Vector3 to)
    {
        Vector3 At(int k) => _mesh.Point(t, k) == from ? to : _mesh.Places[_mesh.Point(t, k)];
        return (At(0), At(1), At(2));
    }

    private bool Turns(int t, int from, Vector3 to)
    {
        Vector3 a = _mesh.Places[_mesh.Point(t, 0)], before = Vector3.Cross(_mesh.Places[_mesh.Point(t, 1)] - a, _mesh.Places[_mesh.Point(t, 2)] - a);
        (Vector3 x, Vector3 y, Vector3 z) = Moved(t, from, to);
        Vector3 after = Vector3.Cross(y - x, z - x);
        float sizes = before.Length() * after.Length();
        return before.LengthSquared() > 0 && (sizes <= 0 || Vector3.Dot(before, after) < Turned * sizes);
    }

    // The vertex at a point that looks most like the one given: closest in texture coordinates, then in normal.
    private int Nearest(int vertex, int point) =>
        _mesh.Around(point).Select(t => _mesh.Vertex(t, _mesh.Corner(t, point))).Distinct().OrderBy(v => Apart(vertex, v)).ThenBy(v => Bend(vertex, v)).ThenBy(v => v).First();

    private float Apart(int a, int b)
    {
        float[] uvs = _vertices.Uvs;
        if (uvs.Length < _vertices.Count * 2) return 0;
        return Vector2.DistanceSquared(new(uvs[a * 2], uvs[a * 2 + 1]), new(uvs[b * 2], uvs[b * 2 + 1]));
    }

    // From 0 for two vertices that face one way to 1 for two that face opposite ways.
    private float Bend(int a, int b)
    {
        float[] n = _vertices.Normals;
        if (n.Length < _vertices.Count * 3) return 0;
        return (1 - Vector3.Dot(new(n[a * 3], n[a * 3 + 1], n[a * 3 + 2]), new(n[b * 3], n[b * 3 + 1], n[b * 3 + 2]))) / 2;
    }

    // The share of two vertices' weight that is on different bones.
    private float Pull(int a, int b)
    {
        if (_vertices.Skin is not { } skin || skin.Weights.Length < _vertices.Count * skin.Influences) return 0;
        Dictionary<int, float> left = [];
        for (int k = 0; k < skin.Influences; k++)
        {
            int i = a * skin.Influences + k, j = b * skin.Influences + k;
            left[skin.Bones[i]] = left.GetValueOrDefault(skin.Bones[i]) + skin.Weights[i];
            left[skin.Bones[j]] = left.GetValueOrDefault(skin.Bones[j]) - skin.Weights[j];
        }

        return Math.Min(left.Values.Sum(MathF.Abs) / 2, 1);
    }
}
