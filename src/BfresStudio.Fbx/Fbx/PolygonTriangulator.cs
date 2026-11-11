using System.Numerics;

namespace BfresStudio.Fbx;

/// <summary>Cuts a polygon into triangles over its own corners.</summary>
/// <remarks>
/// A triangle is itself, a quad is cut along its shorter diagonal, and a larger polygon is cut by clipping ears: the corners are projected onto the plane the polygon lies in, and a corner whose
/// triangle is wound the way the polygon is and holds no other corner is cut off, until three are left. A polygon that is degenerate falls back to a fan.
/// </remarks>
internal static class PolygonTriangulator
{
    // Triples of indices into the polygon's corners, wound as the polygon is.
    public static List<int> Triangulate(IReadOnlyList<Vector3> corners)
    {
        int n = corners.Count;
        if (n < 3) return [];
        if (n == 3) return [0, 1, 2];
        if (n == 4)
        {
            bool first = Vector3.DistanceSquared(corners[0], corners[2]) <= Vector3.DistanceSquared(corners[1], corners[3]);
            return first ? [0, 1, 2, 0, 2, 3] : [0, 1, 3, 1, 2, 3];
        }

        Vector3 normal = Newell(corners);
        if (normal.LengthSquared() < 1e-20f) return Fan(n);

        // Drop the axis the normal points along most, so the polygon can be judged in two dimensions.
        Vector3 a = Vector3.Abs(normal);
        int drop = a.X >= a.Y && a.X >= a.Z ? 0 : a.Y >= a.Z ? 1 : 2;
        Vector2[] flat = [.. corners.Select(c => Project(c, drop))];
        float area = 0;
        for (int i = 0; i < n; i++) area += flat[i].X * flat[(i + 1) % n].Y - flat[(i + 1) % n].X * flat[i].Y;
        float sign = area < 0 ? -1f : 1f;

        List<int> remaining = [.. Enumerable.Range(0, n)];
        List<int> result = [];
        int guard = n * n;
        while (remaining.Count > 3 && guard-- > 0)
        {
            bool cut = false;
            for (int i = 0; i < remaining.Count; i++)
            {
                int p = remaining[(i + remaining.Count - 1) % remaining.Count], c = remaining[i], x = remaining[(i + 1) % remaining.Count];
                if (Cross(flat[p], flat[c], flat[x]) * sign <= 0) continue;
                if (remaining.Any(o => o != p && o != c && o != x && Inside(flat[o], flat[p], flat[c], flat[x]))) continue;

                result.AddRange([p, c, x]);
                remaining.RemoveAt(i);
                cut = true;
                break;
            }
            if (!cut) return Fan(n);
        }
        if (remaining.Count == 3) result.AddRange(remaining);
        return result;
    }

    private static List<int> Fan(int n)
    {
        List<int> result = [];
        for (int i = 1; i < n - 1; i++) result.AddRange([0, i, i + 1]);
        return result;
    }

    private static Vector3 Newell(IReadOnlyList<Vector3> p)
    {
        Vector3 n = Vector3.Zero;
        for (int i = 0; i < p.Count; i++)
        {
            Vector3 a = p[i], b = p[(i + 1) % p.Count];
            n += new Vector3((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y));
        }
        return n;
    }

    private static Vector2 Project(Vector3 v, int drop) => drop switch { 0 => new Vector2(v.Y, v.Z), 1 => new Vector2(v.Z, v.X), _ => new Vector2(v.X, v.Y) };

    private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(a, b, p), d2 = Cross(b, c, p), d3 = Cross(c, a, p);
        bool negative = d1 < 0 || d2 < 0 || d3 < 0, positive = d1 > 0 || d2 > 0 || d3 > 0;
        return !(negative && positive);
    }
}
