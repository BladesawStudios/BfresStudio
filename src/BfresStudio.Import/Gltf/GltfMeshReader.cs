using System.Numerics;
using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>Turns the mesh nodes of a glTF file into triangle meshes in the game's space, one for each run of triangles a node's mesh has.</summary>
/// <remarks>
/// Skinned meshes are posed by their joints at rest, others by their node. Unskinned children of a bone, and meshes fully weighted to one bone, ride it. Multi-material meshes are named by material,
/// and notes say what was left out.
/// </remarks>
internal sealed class GltfMeshReader(GltfFile file, IReadOnlyList<GltfNode> nodes, GltfSkeleton skeleton, ImportSpace space, ModelImportOptions options, GltfSurfaces surfaces)
{
    // Joint nodes and their inverse bind matrices.
    private sealed record Skin(int[] Joints, Matrix4x4[] Inverse);

    private readonly List<string> _notes = [];

    public IReadOnlyList<string> Notes => _notes;

    public List<ImportedMesh> Read()
    {
        List<ImportedMesh> meshes = [];
        JsonArray held = file.List("meshes");
        int skipped = 0;
        bool morphs = false, made = false;
        for (int node = 0; node < nodes.Count; node++)
        {
            if (nodes[node].Mesh < 0 || nodes[node].Name == GltfCarrier.Name || held[nodes[node].Mesh]?["primitives"] is not JsonArray runs) continue;
            Skin? skin = Joints(nodes[node].Skin);
            foreach (JsonObject run in runs.OfType<JsonObject>())
            {
                if (GltfPrimitive.Read(file, run) is not { } primitive)
                {
                    skipped++;
                    continue;
                }

                int material = surfaces.Of(run["material"]?.GetValue<int>());
                string own = nodes[node].Name.Length > 0 ? nodes[node].Name : held[nodes[node].Mesh]?["name"]?.GetValue<string>() ?? $"Mesh {node}";
                meshes.Add(Mesh(node, runs.Count > 1 ? $"{own}_{surfaces.Materials[material].Name}" : own, material, primitive, skin));
                morphs |= run["targets"] is JsonArray { Count: > 0 };
                made |= primitive.Normals is null && options.GenerateNormals;
            }
        }

        if (skipped > 0) _notes.Add($"Left out {Words.Count(skipped, "part")} not made of triangles.");
        if (morphs) _notes.Add("Shape keys of the meshes are not imported.");
        if (made) _notes.Add("Some meshes had no normals, so they were made from the triangles.");
        return meshes;
    }

    private Skin? Joints(int index)
    {
        if (index < 0 || index >= file.List("skins").Count || file.List("skins")[index] is not JsonObject skin) return null;
        int[] joints = [.. (skin["joints"] as JsonArray ?? []).Select(j => j!.GetValue<int>())];
        if (joints.Any(j => (uint)j >= (uint)nodes.Count)) throw new InvalidDataException("A skin of the file names a joint it does not have.");
        float[] values = skin["inverseBindMatrices"] is { } accessor ? file.Floats(accessor.GetValue<int>()) : [];
        // Column-major for column vectors reads as row-major for row vectors.
        Matrix4x4 At(int m)
        {
            Matrix4x4 matrix = Matrix4x4.Identity;
            if ((m + 1) * 16 <= values.Length)
                for (int i = 0; i < 16; i++) matrix[i / 4, i % 4] = values[m * 16 + i];
            return matrix;
        }

        return new Skin(joints, [.. joints.Select((_, i) => At(i))]);
    }

    private ImportedMesh Mesh(int node, string name, int material, GltfPrimitive primitive, Skin? skin)
    {
        Matrix4x4[] placed = Placements(node, primitive, skin);
        Vector3[] positions = [.. primitive.Positions.Select((p, v) => space.PointToGame(Vector3.Transform(p, placed[v])))];
        uint[] indices = primitive.Indices;
        if (space.Flips ^ (ImportSpace.Determinant(placed[0]) < 0))
            indices = [.. indices.Select((_, i) => indices[(i % 3) switch { 1 => i + 1, 2 => i - 1, _ => i }])];
        ImportedSkin weights = ImportedSkin.Of(Pulls(primitive, skin), options.MaxInfluences, skeleton.At(node));
        return new ImportedMesh
        {
            Name = name, MaterialIndex = material, Positions = positions, Normals = Normals(primitive, placed, positions, indices), Uvs = primitive.Uvs, Colors = primitive.Colors,
            Influences = weights.Influences, BoneIndices = weights.Bones, Weights = weights.Weights, RigidBone = weights.RigidBone, Indices = indices,
        };
    }

    // Blended joint matrices per vertex, or the node's when unskinned.
    private Matrix4x4[] Placements(int node, GltfPrimitive primitive, Skin? skin)
    {
        if (skin is null || primitive.Pulls is not { } pulls) return [.. Enumerable.Repeat(skeleton.World[node], primitive.Positions.Length)];
        Matrix4x4[] joints = [.. skin.Joints.Select((joint, i) => skin.Inverse[i] * skeleton.World[joint])];
        return [.. pulls.Select(mine =>
        {
            float total = mine.Sum(p => p.Weight);
            if (total <= 0f) return Matrix4x4.Identity;
            Matrix4x4 blended = default;
            foreach ((int joint, float weight) in mine) blended += Joint(joints, joint) * (weight / total);
            return blended;
        })];
    }

    private static T Joint<T>(T[] joints, int at) => (uint)at < (uint)joints.Length ? joints[at] : throw new InvalidDataException("A vertex of the file follows a joint its skin does not have.");

    // A bone named twice has its weights summed. Null when unskinned.
    private List<IReadOnlyList<(int Bone, float Weight)>>? Pulls(GltfPrimitive primitive, Skin? skin) => skin is null || primitive.Pulls is not { } pulls ? null
        : [.. pulls.Select(mine => (IReadOnlyList<(int, float)>)[.. mine.GroupBy(p => skeleton.At(Joint(skin.Joints, p.Joint))).Select(g => (g.Key, g.Sum(p => p.Weight)))])];

    private Vector3[] Normals(GltfPrimitive primitive, Matrix4x4[] placed, Vector3[] positions, uint[] indices)
    {
        if (primitive.Normals is { } normals)
            return [.. normals.Select((n, v) =>
            {
                Matrix4x4.Invert(placed[v], out Matrix4x4 inverse);
                Vector3 carried = space.DirectionToGame(ImportSpace.CarryNormal(n, inverse));
                return carried.LengthSquared() > 0f ? Vector3.Normalize(carried) : Vector3.UnitY;
            })];
        if (!options.GenerateNormals) return [];
        // Split vertices at one position are one surface point.
        Dictionary<Vector3, int> places = [];
        int[]? shared = options.SmoothNormals ? [.. positions.Select(p => places.TryAdd(p, places.Count) ? places.Count - 1 : places[p])] : null;
        return MeshNormals.From(positions, indices, shared);
    }
}
