using System.Numerics;
using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>Turns the mesh nodes of a glTF file into triangle meshes in the game's space, one for each run of triangles a node's mesh has.</summary>
/// <remarks>
/// A skinned mesh's vertices are put where its joints put them at rest, which is where the weights mean what they say; any other mesh's are put where its node stands. A mesh with no skin that hangs
/// from a bone rides it, and so does one whose every vertex is weighted wholly to one bone. A mesh named after one node is told apart by its material where it has several runs. The notes say what
/// was left out.
/// </remarks>
internal sealed class GltfMeshReader(GltfFile file, IReadOnlyList<GltfNode> nodes, GltfSkeleton skeleton, ImportSpace space, ModelImportOptions options, GltfSurfaces surfaces)
{
    // A skin's joints, as the nodes they are and the matrices that take a vertex from the mesh into each joint's own space.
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

        if (skipped > 0) _notes.Add($"Left out {skipped:N0} part(s) that are not made of triangles.");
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
        // A matrix written column by column for column vectors reads row by row as the row-vector matrix.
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
            Name = name, MaterialIndex = material, Positions = positions, Normals = Normals(primitive, placed, positions, indices), Uvs = primitive.Uvs, Colors = primitive.Colors, UvSetsInFile = primitive.UvSets,
            Influences = weights.Influences, BoneIndices = weights.Bones, Weights = weights.Weights, RigidBone = weights.RigidBone, Indices = indices,
        };
    }

    // The matrix that places each vertex in the file's space: its joints' blended by their weights, or the node's where nothing skins it.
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

    // Each vertex's bones, with the weights of a bone named twice added together; null where the mesh is not skinned.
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
        // Vertices at one place are one point of the surface, however the file had to split them.
        Dictionary<Vector3, int> places = [];
        int[]? shared = options.SmoothNormals ? [.. positions.Select(p => places.TryAdd(p, places.Count) ? places.Count - 1 : places[p])] : null;
        return MeshNormals.From(positions, indices, shared);
    }
}
