using System.Numerics;

namespace BfresStudio;

/// <summary>For each vertex of an imported mesh, the vertices of the object it replaces that it may stand for, likeliest first.</summary>
/// <remarks>
/// Those are the ones at its place, ordered by how near their first texture coordinates are to its own; for a vertex that has moved, those with the same coordinates, ordered by distance; and
/// otherwise the nearest one.
/// </remarks>
internal static class VertexSources
{
    private const float Place = 1e-4f;
    // Coordinates that more vertices than this share say too little to find one by.
    private const int Shared = 64;

    public static int[][] Of(ShapeData was, ImportedMesh now)
    {
        Vector3[] places = [.. Enumerable.Range(0, was.VertexCount).Select(v => new Vector3(was.Positions[v * 3], was.Positions[v * 3 + 1], was.Positions[v * 3 + 2]))];
        Vector2[] coordinates = [.. Enumerable.Range(0, was.VertexCount).Select(v => was.Uvs.Length >= v * 2 + 2 ? new Vector2(was.Uvs[v * 2], was.Uvs[v * 2 + 1]) : default)];
        NearestPoint nearest = new(places);
        ILookup<Vector2, int> alike = Enumerable.Range(0, places.Length).ToLookup(v => coordinates[v]);
        Vector2[] own = now.Uvs.Length > 0 ? now.Uvs[0] : [];
        return [.. now.Positions.Select((at, v) =>
        {
            Vector2 uv = v < own.Length ? own[v] : default;
            List<int> here = nearest.Within(at, Place);
            if (here.Count > 0) return [.. here.OrderBy(i => Vector2.DistanceSquared(coordinates[i], uv))];
            int[] same = [.. alike[uv].Take(Shared + 1)];
            if (same.Length is > 0 and <= Shared) return [.. same.OrderBy(i => Vector3.DistanceSquared(places[i], at))];
            return nearest.Nearest(at) is >= 0 and var closest ? new[] { closest } : [];
        })];
    }
}
