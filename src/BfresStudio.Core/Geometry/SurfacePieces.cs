using System.Numerics;

namespace BfresStudio;

/// <summary>The separate pieces a surface is made of, with how many triangles each still has.</summary>
/// <remarks>Triangles that share a point belong to one piece. <see cref="Cost"/> says what is lost when a piece goes altogether: its area times the square of how far across it is.</remarks>
internal sealed class SurfacePieces
{
    private readonly int[] _piece;
    private readonly int[] _left;
    private readonly double[] _worth;

    public SurfacePieces(SurfaceMesh mesh)
    {
        _piece = [.. Enumerable.Range(0, mesh.Places.Length)];
        for (int t = 0; t < mesh.TriangleCount; t++)
        {
            if (mesh.Removed(t)) continue;
            _piece[Root(mesh.Point(t, 1))] = Root(mesh.Point(t, 0));
            _piece[Root(mesh.Point(t, 2))] = Root(mesh.Point(t, 0));
        }

        for (int p = 0; p < _piece.Length; p++) _piece[p] = Root(p);
        (_left, _worth) = (new int[_piece.Length], new double[_piece.Length]);
        Vector3[] min = [.. Enumerable.Repeat(new Vector3(float.MaxValue), _piece.Length)], max = [.. Enumerable.Repeat(new Vector3(float.MinValue), _piece.Length)];
        for (int t = 0; t < mesh.TriangleCount; t++)
        {
            if (mesh.Removed(t)) continue;
            Vector3 a = mesh.Places[mesh.Point(t, 0)], b = mesh.Places[mesh.Point(t, 1)], c = mesh.Places[mesh.Point(t, 2)];
            int piece = _piece[mesh.Point(t, 0)];
            _left[piece]++;
            _worth[piece] += Vector3.Cross(b - a, c - a).Length() / 2;
            min[piece] = Vector3.Min(min[piece], Vector3.Min(a, Vector3.Min(b, c)));
            max[piece] = Vector3.Max(max[piece], Vector3.Max(a, Vector3.Max(b, c)));
        }

        for (int p = 0; p < _piece.Length; p++)
            if (_left[p] > 0) _worth[p] *= Vector3.DistanceSquared(min[p], max[p]);
    }

    // What taking this many triangles from the piece of a point costs: nothing while the piece keeps one.
    public double Cost(int point, int triangles) => triangles >= _left[_piece[point]] ? _worth[_piece[point]] : 0;

    public void Lose(int point, int triangles) => _left[_piece[point]] -= triangles;

    private int Root(int point)
    {
        while (_piece[point] != point) point = _piece[point] = _piece[_piece[point]];
        return point;
    }
}
