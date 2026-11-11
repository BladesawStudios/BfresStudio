using System.Numerics;

namespace BfresStudio.Fbx;

/// <summary>Turns the mesh nodes of an FBX file into triangle meshes in the game's space: node transforms baked in, polygons cut into triangles, one mesh for each material a node uses.</summary>
/// <remarks>
/// <para>
/// A vertex is a control point together with the normal, UV sets and colour a corner gives it, and corners that agree are one vertex, so a smooth surface is not split along every polygon edge. Positions are
/// taken from the node's geometry through its geometric transform and the matrix it was bound at (a skin's, where there is one, which is where the weights mean what they say), then to the game's space.
/// Normals are carried the same way by the inverse transpose, and the winding of a triangle is reversed when the changes of space turned the model inside out.
/// </para>
/// <para>
/// A mesh with no skin that hangs from a bone rides it, and so does one whose every vertex is weighted wholly to a single bone. Normals a file lacks are made, smoothed across the polygons that share a control point or flat, as the options ask.
/// </para>
/// </remarks>
internal sealed class FbxMeshBuilder(FbxScene scene, FbxTransforms transforms, FbxSpace space, ModelImportOptions options, FbxSkeletonBuilder.Result skeleton, FbxMaterialReader materials)
{
    private readonly record struct Key(int ControlPoint, Vector3 Normal, Vector2 Uv0, Vector2 Uv1, Vector4 Color, int Face);

    public List<ImportedMesh> Build()
    {
        List<ImportedMesh> meshes = [];
        foreach (FbxObject model in scene.Objects.Where(o => o.Kind == "Model"))
            if (scene.ChildrenOf(model.Id, "Geometry").FirstOrDefault(g => g.Type == "Mesh") is { } geometry) BuildModel(model, geometry, meshes);
        return meshes;
    }

    private void BuildModel(FbxObject model, FbxObject geometryObject, List<ImportedMesh> output)
    {
        FbxGeometry geometry = new(geometryObject.Node);
        (Matrix4x4? bind, Dictionary<int, List<(int Bone, float Weight)>> weights) = new FbxSkinReader(scene, skeleton).Read(geometryObject);
        Matrix4x4 file = transforms.Geometric(model) * (bind ?? transforms.World(model));
        Matrix4x4.Invert(file, out Matrix4x4 inverse);

        Vector3[] positions = [.. geometry.Positions.Select(p => space.PointToGame(Vector3.Transform(p, file)))];
        bool flip = space.Flips ^ (Determinant3(file) < 0);

        FbxObject[] slots = [.. scene.ChildrenOf(model.Id, "Material")];
        Dictionary<int, List<int>> bySlot = [];
        for (int p = 0; p < geometry.Polygons.Count; p++)
        {
            int slot = geometry.MaterialOf(p, geometry.Polygons[p].First);
            if (!bySlot.TryGetValue(slot, out List<int>? list)) bySlot[slot] = list = [];
            list.Add(p);
        }

        foreach ((int slot, List<int> polygons) in bySlot.OrderBy(s => s.Key))
        {
            int material = slots.Length == 0 ? materials.Default() : materials.IndexOf(slots[Math.Min(slot, slots.Length - 1)]);
            string name = bySlot.Count > 1 ? $"{model.Name}_{materials.Materials[material].Name}" : model.Name;
            output.Add(BuildGroup(model, geometry, polygons, positions, inverse, flip, weights, material, name));
        }
    }

    private ImportedMesh BuildGroup(FbxObject model, FbxGeometry g, List<int> polygons, Vector3[] positions, Matrix4x4 inverse, bool flip, Dictionary<int, List<(int Bone, float Weight)>> weights, int material, string name)
    {
        List<Key> keys = [];
        List<Vector3> normals = [];
        Dictionary<Key, int> joined = [];
        List<uint> indices = [];
        bool hasNormals = g.Normals is not null;

        int VertexOf(int corner, int polygon)
        {
            int cp = g.Corners[corner];
            Vector3 normal = Vector3.Zero;
            if (g.Normals is { } layer && layer.Slot(corner, cp, polygon) is var ns && layer.Has(ns)) normal = CarryNormal(layer.Vec3(ns), inverse);
            Key key = new(cp, normal, UvAt(g, 0, corner, cp, polygon), UvAt(g, 1, corner, cp, polygon), ColourAt(g, corner, cp, polygon), hasNormals || options.SmoothNormals ? -1 : polygon);
            if (joined.TryGetValue(key, out int known)) return known;

            keys.Add(key);
            normals.Add(normal);
            return joined[key] = keys.Count - 1;
        }

        foreach (int polygon in polygons)
        {
            (int first, int length) = g.Polygons[polygon];
            List<int> tris = PolygonTriangulator.Triangulate([.. Enumerable.Range(first, length).Select(c => positions[g.Corners[c]])]);
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int a = VertexOf(first + tris[t], polygon), b = VertexOf(first + tris[t + 1], polygon), c = VertexOf(first + tris[t + 2], polygon);
                indices.AddRange(flip ? [(uint)a, (uint)c, (uint)b] : [(uint)a, (uint)b, (uint)c]);
            }
        }

        Vector3[] outPositions = [.. keys.Select(k => positions[k.ControlPoint])];
        Vector3[] outNormals = hasNormals ? [.. normals.Select(n => n.LengthSquared() > 0 ? Vector3.Normalize(n) : Vector3.UnitY)]
            : options.GenerateNormals ? MadeNormals(outPositions, [.. keys.Select(k => k.ControlPoint)], indices) : [];

        int uvSets = Math.Min(g.Uvs.Count, 2);
        Vector2[][] uvs = [.. Enumerable.Range(0, uvSets).Select(s => keys.Select(k => Fix(s == 0 ? k.Uv0 : k.Uv1)).ToArray())];
        Vector4[] colours = g.Colors is null ? [] : [.. keys.Select(k => k.Color)];

        (int influences, int[] boneIndices, float[] boneWeights) = Skin([.. keys.Select(k => k.ControlPoint)], weights);
        int rigid = influences == 0 && skeleton.NearestBone.TryGetValue(model.Id, out long owner) && skeleton.IndexOf.TryGetValue(owner, out int bone) ? bone : -1;

        // A mesh every vertex of which is weighted wholly to one bone is not skinned at all: it rides that bone.
        int[] used = [.. boneIndices.Where((_, i) => boneWeights[i] > 0.001f).Distinct()];
        if (influences == 1 && used.Length == 1)
        {
            rigid = used[0];
            (influences, boneIndices, boneWeights) = (0, [], []);
        }
        return new ImportedMesh
        {
            Name = name, MaterialIndex = material, Positions = outPositions, Normals = outNormals, Uvs = uvs, Colors = colours,
            UvSetsInFile = g.Uvs.Count, Influences = influences, BoneIndices = boneIndices, Weights = boneWeights, RigidBone = rigid, Indices = [.. indices],
        };
    }

    // The most bones any vertex has (at most the option's), and each vertex's strongest ones with weights that add up to one.
    private (int Influences, int[] Bones, float[] Weights) Skin(int[] controlPoints, Dictionary<int, List<(int Bone, float Weight)>> weights)
    {
        if (weights.Count == 0) return (0, [], []);

        int influences = Math.Clamp(controlPoints.Max(cp => weights.TryGetValue(cp, out var l) ? l.Count : 0), 1, options.MaxInfluences);
        int[] bones = new int[controlPoints.Length * influences];
        float[] values = new float[controlPoints.Length * influences];
        for (int v = 0; v < controlPoints.Length; v++)
        {
            if (!weights.TryGetValue(controlPoints[v], out var list) || list.Count == 0) continue;

            var top = list.OrderByDescending(w => w.Weight).Take(influences).ToArray();
            float sum = top.Sum(w => w.Weight);
            for (int k = 0; k < top.Length; k++)
            {
                bones[v * influences + k] = top[k].Bone;
                values[v * influences + k] = sum > 0 ? top[k].Weight / sum : 0;
            }
        }
        return (influences, bones, values);
    }

    // Normals made from the triangles: each vertex takes the area-weighted sum of its triangles', across every vertex of the same control point when smoothing.
    private Vector3[] MadeNormals(Vector3[] positions, int[] controlPoints, List<uint> indices)
    {
        Vector3[] sum = new Vector3[positions.Length];
        for (int t = 0; t + 2 < indices.Count; t += 3)
        {
            int a = (int)indices[t], b = (int)indices[t + 1], c = (int)indices[t + 2];
            Vector3 face = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            sum[a] += face;
            sum[b] += face;
            sum[c] += face;
        }
        if (options.SmoothNormals)
        {
            Dictionary<int, Vector3> byPoint = [];
            for (int v = 0; v < sum.Length; v++) byPoint[controlPoints[v]] = byPoint.GetValueOrDefault(controlPoints[v]) + sum[v];
            for (int v = 0; v < sum.Length; v++) sum[v] = byPoint[controlPoints[v]];
        }
        return [.. sum.Select(n => n.LengthSquared() > 0 ? Vector3.Normalize(n) : Vector3.UnitY)];
    }

    private Vector3 CarryNormal(Vector3 n, Matrix4x4 inverse) =>
        space.DirectionToGame(new Vector3(Vector3.Dot(n, new Vector3(inverse.M11, inverse.M12, inverse.M13)), Vector3.Dot(n, new Vector3(inverse.M21, inverse.M22, inverse.M23)), Vector3.Dot(n, new Vector3(inverse.M31, inverse.M32, inverse.M33))));

    private static Vector2 UvAt(FbxGeometry g, int set, int corner, int cp, int polygon) =>
        set < g.Uvs.Count && g.Uvs[set].Slot(corner, cp, polygon) is var s && g.Uvs[set].Has(s) ? g.Uvs[set].Vec2(s) : Vector2.Zero;

    private static Vector4 ColourAt(FbxGeometry g, int corner, int cp, int polygon) =>
        g.Colors is { } layer && layer.Slot(corner, cp, polygon) is var s && layer.Has(s) ? layer.Vec4(s) : Vector4.One;

    // A UV as the game wants it: the file's V runs up from the bottom of the picture and the game's runs down from the top.
    private Vector2 Fix(Vector2 uv) => options.FlipV ? new Vector2(uv.X, 1f - uv.Y) : uv;

    private static float Determinant3(Matrix4x4 m) =>
        Vector3.Dot(Vector3.Cross(new Vector3(m.M11, m.M12, m.M13), new Vector3(m.M21, m.M22, m.M23)), new Vector3(m.M31, m.M32, m.M33));
}
