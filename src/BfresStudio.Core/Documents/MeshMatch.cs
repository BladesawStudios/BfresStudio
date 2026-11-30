using System.Numerics;

namespace BfresStudio;

/// <summary>How like one imported mesh another is.</summary>
/// <remarks>A relit mesh has the same triangles, textured and skinned alike, and other normals at some of their corners.</remarks>
public enum MeshLikeness
{
    Different,
    Relit,
    Same,
}

/// <summary>Compares the surfaces two imported meshes draw: their triangles, and how those are lit, textured and skinned.</summary>
/// <remarks>
/// Triangles are matched by where their corners are, so it does not matter how either mesh numbers, splits or orders them, and one too thin to cover anything need not have a like. Positions, normals, both
/// sets of texture coordinates and bone weights agree within what another tool's own storing of them changes. A mesh may follow fewer bones than the original where those it leaves out are the weakest.
/// </remarks>
public static class MeshMatch
{
    private const float Place = 1e-4f, Direction = 2e-2f, Texture = 2e-4f, Weight = 6e-3f;
    // The side of a cell triangles are filed in by their middles, which must be larger than any two matching ones lie apart.
    private const float Cell = 1e-3f;

    private readonly record struct Corner(Vector3 Position, Vector3 Normal, Vector2 First, Vector2 Second, int Vertex);

    public static MeshLikeness Compare(ImportedModel original, ImportedMesh was, ImportedModel changed, ImportedMesh now)
    {
        if (was.Uvs.Length != now.Uvs.Length || (was.Normals.Length > 0) != (now.Normals.Length > 0)) return MeshLikeness.Different;
        List<Corner[]> before = Triangles(was), after = Triangles(now), seen = [.. before.Where(Covers)], shown = [.. after.Where(Covers)];
        if (seen.Count == 0 || shown.Count == 0)
            return seen.Count == shown.Count && was.Indices.Length == now.Indices.Length && was.Positions.SequenceEqual(now.Positions) ? MeshLikeness.Same : MeshLikeness.Different;
        Dictionary<int, Dictionary<string, float>> wasPulls = [], nowPulls = [];
        bool Weighted(Corner a, Corner b) => Weights(Pulls(original, was, a.Vertex, wasPulls), Pulls(changed, now, b.Vertex, nowPulls));
        bool Both(bool lit) => Covered(seen, after, lit, Weighted) && Covered(shown, before, lit, (a, b) => Weighted(b, a));
        return Both(true) ? MeshLikeness.Same : Both(false) ? MeshLikeness.Relit : MeshLikeness.Different;
    }

    // Whether a triangle is wider across its longest side than two places are apart that count as one.
    private static bool Covers(Corner[] triangle)
    {
        Vector3 a = triangle[1].Position - triangle[0].Position, b = triangle[2].Position - triangle[0].Position;
        float longest = MathF.Max(MathF.Max(a.Length(), b.Length()), (b - a).Length());
        return Vector3.Cross(a, b).Length() > Place * longest;
    }

    private static List<Corner[]> Triangles(ImportedMesh mesh)
    {
        Corner At(uint index)
        {
            int v = (int)index;
            return new Corner(mesh.Positions[v], v < mesh.Normals.Length ? mesh.Normals[v] : default,
                mesh.Uvs.Length > 0 && v < mesh.Uvs[0].Length ? mesh.Uvs[0][v] : default, mesh.Uvs.Length > 1 && v < mesh.Uvs[1].Length ? mesh.Uvs[1][v] : default, v);
        }

        List<Corner[]> triangles = new(mesh.Indices.Length / 3);
        for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
        {
            triangles.Add([At(mesh.Indices[i]), At(mesh.Indices[i + 1]), At(mesh.Indices[i + 2])]);
        }

        return triangles;
    }

    // Whether every triangle of the first has a like one, wound the same way, among the second's.
    private static bool Covered(List<Corner[]> these, List<Corner[]> those, bool lit, Func<Corner, Corner, bool> weighted)
    {
        Dictionary<(long, long, long), List<Corner[]>> filed = [];
        foreach (Corner[] triangle in those)
        {
            var key = CellOf(Middle(triangle));
            if (!filed.TryGetValue(key, out List<Corner[]>? cell)) filed[key] = cell = [];
            cell.Add(triangle);
        }

        bool Like(Corner a, Corner b) => Near(a.Position, b.Position, Place + a.Position.Length() * 1e-6f) && (!lit || Near(a.Normal, b.Normal, Direction))
            && Near(a.First, b.First, Texture + a.First.Length() * 1e-6f) && Near(a.Second, b.Second, Texture + a.Second.Length() * 1e-6f) && weighted(a, b);
        bool Twin(Corner[] a, Corner[] b) => Enumerable.Range(0, 3).Any(turn => Like(a[0], b[turn]) && Like(a[1], b[(turn + 1) % 3]) && Like(a[2], b[(turn + 2) % 3]));
        foreach (Corner[] triangle in these)
        {
            var (x, y, z) = CellOf(Middle(triangle));
            bool found = false;
            for (int i = 0; i < 27 && !found; i++)
                if (filed.TryGetValue((x + i % 3 - 1, y + i / 3 % 3 - 1, z + i / 9 - 1), out List<Corner[]>? near))
                    found = near.Any(other => Twin(triangle, other));
            if (!found) return false;
        }

        return true;
    }

    private static Vector3 Middle(Corner[] triangle) => (triangle[0].Position + triangle[1].Position + triangle[2].Position) / 3f;

    private static (long, long, long) CellOf(Vector3 at) => ((long)MathF.Floor(at.X / Cell), (long)MathF.Floor(at.Y / Cell), (long)MathF.Floor(at.Z / Cell));

    private static bool Near(Vector3 a, Vector3 b, float within) => Vector3.DistanceSquared(a, b) <= within * within;

    private static bool Near(Vector2 a, Vector2 b, float within) => Vector2.DistanceSquared(a, b) <= within * within;

    // A vertex's weights by the bones' names. A mesh that rides a bone follows it alone.
    private static Dictionary<string, float> Pulls(ImportedModel model, ImportedMesh mesh, int vertex, Dictionary<int, Dictionary<string, float>> made)
    {
        if (made.TryGetValue(vertex, out Dictionary<string, float>? pulls)) return pulls;
        made[vertex] = pulls = new Dictionary<string, float>(StringComparer.Ordinal);
        string? Named(int bone) => (uint)bone < (uint)model.Bones.Count ? model.Bones[bone].Name : null;
        for (int k = 0; k < mesh.Influences; k++)
        {
            int at = vertex * mesh.Influences + k;
            if (mesh.Weights[at] > 0f && Named(mesh.BoneIndices[at]) is { } name) pulls[name] = pulls.GetValueOrDefault(name) + mesh.Weights[at];
        }

        if (mesh.Influences == 0 && Named(mesh.RigidBone) is { } rides) pulls[rides] = 1f;
        return pulls;
    }

    // A weight too small to tell from none may be left out, and so may the weakest where the rest are what they were of the whole.
    private static bool Weights(Dictionary<string, float> was, Dictionary<string, float> now)
    {
        if (now.Keys.Any(bone => !was.ContainsKey(bone) && now[bone] > Weight)) return false;
        float kept = was.Where(p => now.ContainsKey(p.Key)).Sum(p => p.Value), weakest = now.Count == 0 ? 0f : now.Values.Min();
        if (kept <= 0f) return was.Count == 0;
        foreach (var (bone, weight) in was)
            if (now.TryGetValue(bone, out float held))
            {
                if (MathF.Abs(held - weight / kept) > Weight) return false;
            }
            else if (weight > Weight && (now.Count < 4 || weight / kept > weakest + Weight)) return false;

        return true;
    }
}
