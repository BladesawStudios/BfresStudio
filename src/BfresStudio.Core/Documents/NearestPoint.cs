using System.Numerics;

namespace BfresStudio;

/// <summary>Finds, among a set of points, the one nearest a place and those within a distance of it.</summary>
/// <remarks>The points are sorted into a tree that halves them along each axis in turn; a search leaves out a half that lies farther off than what it has found.</remarks>
internal sealed class NearestPoint
{
    private readonly Vector3[] _points;
    private readonly int[] _order;

    public NearestPoint(Vector3[] points)
    {
        _points = points;
        _order = [.. Enumerable.Range(0, points.Length)];
        Sort(0, points.Length, 0);
    }

    // -1 where there are no points.
    public int Nearest(Vector3 at)
    {
        int best = -1;
        float reach = float.PositiveInfinity;
        Search(0, _points.Length, 0, at, ref reach, (int point, float distance, ref float within) => (best, within) = (point, distance));
        return best;
    }

    public List<int> Within(Vector3 at, float radius)
    {
        List<int> found = [];
        float reach = radius * radius;
        Search(0, _points.Length, 0, at, ref reach, (int point, float _, ref float _) => found.Add(point));
        return found;
    }

    private delegate void Found(int point, float distance, ref float reach);

    private void Sort(int from, int to, int axis)
    {
        if (to - from < 2) return;
        Array.Sort(_order, from, to - from, Comparer<int>.Create((a, b) => _points[a][axis].CompareTo(_points[b][axis])));
        int middle = (from + to) / 2;
        Sort(from, middle, (axis + 1) % 3);
        Sort(middle + 1, to, (axis + 1) % 3);
    }

    private void Search(int from, int to, int axis, Vector3 at, ref float reach, Found found)
    {
        if (from >= to) return;
        int middle = (from + to) / 2, point = _order[middle];
        float distance = Vector3.DistanceSquared(at, _points[point]), beyond = at[axis] - _points[point][axis];
        if (distance <= reach) found(point, distance, ref reach);
        int next = (axis + 1) % 3;
        if (beyond <= 0f) Search(from, middle, next, at, ref reach, found);
        else Search(middle + 1, to, next, at, ref reach, found);
        if (beyond * beyond > reach) return;
        if (beyond <= 0f) Search(middle + 1, to, next, at, ref reach, found);
        else Search(from, middle, next, at, ref reach, found);
    }
}
