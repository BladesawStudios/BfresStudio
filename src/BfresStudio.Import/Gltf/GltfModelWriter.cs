using System.Numerics;
using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>Writes a model into a glTF file: its bones as nodes in the bind pose, and a mesh for each shape, skinned to the bones that pull on it.</summary>
/// <remarks>
/// A bone's node has the bone's number, so what animates a bone can find it. Shapes follow as nodes of their own, their vertices in model space as the file has them, Y up and in metres, which is also
/// how glTF measures. Every bone is a joint of the one skin, so that a tool which makes an armature of the joints gets the whole skeleton; a shape that rides one bone is skinned wholly to it.
/// </remarks>
internal static class GltfModelWriter
{
    // Returns the nodes written, which a scene's list of roots is added to the root object with.
    public static (JsonArray Nodes, JsonArray Roots) Write(GltfBuilder builder, JsonObject root, ModelData model)
    {
        (JsonArray nodes, JsonArray roots) = ([], []);
        IReadOnlyList<BoneData> bones = model.Skeleton;
        Matrix4x4[] locals = new Matrix4x4[bones.Count];
        for (int i = 0; i < bones.Count; i++)
        {
            BoneData bone = bones[i];
            BonePose pose = new(bone.Scale, bone.Rotation, bone.Position, bone.Compensate);
            Vector3 under = GltfBonePose.Compensates(model, pose, bone.Parent) ? bones[bone.Parent].Scale : Vector3.One;
            (Vector3 scale, Quaternion rotation, Vector3 position) = GltfBonePose.ToGltf(model, pose, under);
            locals[i] = GltfBonePose.Matrix(scale, rotation, position);
            nodes.Add(new JsonObject
            {
                ["name"] = bone.Name,
                ["translation"] = Numbers(position.X, position.Y, position.Z),
                ["rotation"] = Numbers(rotation.X, rotation.Y, rotation.Z, rotation.W),
                ["scale"] = Numbers(scale.X, scale.Y, scale.Z),
            });
        }

        for (int i = 0; i < bones.Count; i++)
        {
            if (Parent(bones, i) is not { } parent) roots.Add(i);
            else if (nodes[parent]!["children"] is JsonArray children) children.Add(i);
            else nodes[parent]!["children"] = new JsonArray(i);
        }

        if (bones.Count > 0) root["skins"] = new JsonArray(Skin(builder, bones, locals));
        Meshes(builder, root, model, nodes, roots);
        return (nodes, roots);
    }

    public static JsonArray Numbers(params float[] values) => new([.. values.Select(v => (JsonNode)(float.IsFinite(v) ? v : 0f))]);

    private static int? Parent(IReadOnlyList<BoneData> bones, int bone) =>
        bones[bone].Parent is var parent && parent >= 0 && parent < bones.Count && parent != bone ? parent : null;

    private static JsonObject Skin(GltfBuilder builder, IReadOnlyList<BoneData> bones, Matrix4x4[] locals)
    {
        Matrix4x4[] inverse = new Matrix4x4[bones.Count];
        for (int i = 0; i < bones.Count; i++)
        {
            Matrix4x4 world = locals[i];
            // The depth guard stops a malformed file whose bones name each other as parents.
            int depth = 0;
            for (int at = i; Parent(bones, at) is { } parent && depth < bones.Count; at = parent, depth++) world *= locals[parent];
            inverse[i] = Matrix4x4.Invert(world, out Matrix4x4 back) ? back : Matrix4x4.Identity;
            // The last column of a joint's matrix is stated exactly, as tools check for it.
            (inverse[i].M14, inverse[i].M24, inverse[i].M34, inverse[i].M44) = (0f, 0f, 0f, 1f);
        }

        return new JsonObject { ["joints"] = new JsonArray([.. Enumerable.Range(0, bones.Count).Select(i => (JsonNode)i)]), ["inverseBindMatrices"] = builder.Matrices(inverse) };
    }

    private static void Meshes(GltfBuilder builder, JsonObject root, ModelData model, JsonArray nodes, JsonArray roots)
    {
        JsonArray meshes = [];
        foreach (ShapeData shape in model.Shapes)
        {
            int n = shape.VertexCount;
            if (n == 0 || shape.Indices.Length < 3) continue;
            JsonObject attributes = new() { ["POSITION"] = builder.Floats(shape.Positions, "VEC3", bounds: true, GltfBuilder.VertexData) };
            if (shape.Normals.Length == n * 3 && shape.Normals.Any(v => v != 0f)) attributes["NORMAL"] = builder.Floats(Unit(shape.Normals), "VEC3", target: GltfBuilder.VertexData);
            if (shape.Uvs.Length == n * 2) attributes["TEXCOORD_0"] = builder.Floats(shape.Uvs, "VEC2", target: GltfBuilder.VertexData);
            Channels(builder, attributes, shape);
            if (model.Skeleton.Count > 0) Weights(builder, attributes, shape, model.Skeleton.Count);
            JsonObject primitive = new() { ["attributes"] = attributes, ["indices"] = builder.Indices(shape.Indices.AsSpan(0, shape.Indices.Length / 3 * 3)) };
            if (shape.MaterialIndex >= 0 && shape.MaterialIndex < model.Materials.Count) primitive["material"] = shape.MaterialIndex;
            meshes.Add(new JsonObject { ["name"] = shape.Name, ["primitives"] = new JsonArray(primitive) });
            JsonObject node = new() { ["name"] = shape.Name, ["mesh"] = meshes.Count - 1 };
            if (model.Skeleton.Count > 0) node["skin"] = 0;
            roots.Add(nodes.Count);
            nodes.Add(node);
        }

        root["meshes"] = meshes;
    }

    // The colour sets, and the texture coordinates after the first, each numbered in the order VertexChannel gives them.
    private static void Channels(GltfBuilder builder, JsonObject attributes, ShapeData shape)
    {
        int colours = 0, coordinates = 1;
        foreach (VertexChannel channel in VertexChannel.Of(shape).Where(c => c.Values.Length == shape.VertexCount * c.Width))
        {
            string name = channel.Colour ? $"COLOR_{colours++}" : $"TEXCOORD_{coordinates++}";
            attributes[name] = builder.Floats(channel.Values, channel.Colour ? "VEC4" : "VEC2", target: GltfBuilder.VertexData);
        }
    }

    // The bones that pull on each vertex, strongest first and adding up to one, four to a set.
    private static void Weights(GltfBuilder builder, JsonObject attributes, ShapeData shape, int bones)
    {
        int n = shape.VertexCount, sets = Math.Max(1, ((shape.Skin?.Influences ?? 1) + 3) / 4);
        ushort[][] joints = [.. Enumerable.Range(0, sets).Select(_ => new ushort[n * 4])];
        float[][] weights = [.. Enumerable.Range(0, sets).Select(_ => new float[n * 4])];
        List<(int Bone, float Weight)> pulls = [];
        for (int v = 0; v < n; v++)
        {
            pulls.Clear();
            if (shape.Skin is { } skin)
                for (int k = 0; k < skin.Influences; k++)
                {
                    (int bone, float weight) = (skin.Bones[v * skin.Influences + k], skin.Weights[v * skin.Influences + k]);
                    if (weight > 0f && bone >= 0 && bone < bones) pulls.Add((bone, weight));
                }

            if (pulls.Count == 0) pulls.Add((shape.Bone >= 0 && shape.Bone < bones ? shape.Bone : 0, 1f));
            pulls.Sort((a, b) => b.Weight.CompareTo(a.Weight));
            float total = pulls.Sum(p => p.Weight);
            for (int k = 0; k < pulls.Count && k < sets * 4; k++) (joints[k / 4][v * 4 + k % 4], weights[k / 4][v * 4 + k % 4]) = ((ushort)pulls[k].Bone, pulls[k].Weight / total);
        }

        for (int set = 0; set < sets; set++)
        {
            attributes[$"JOINTS_{set}"] = builder.Joints(joints[set]);
            attributes[$"WEIGHTS_{set}"] = builder.Floats(weights[set], "VEC4", target: GltfBuilder.VertexData);
        }
    }

    private static float[] Unit(float[] normals)
    {
        float[] unit = new float[normals.Length];
        for (int i = 0; i + 2 < normals.Length; i += 3)
        {
            Vector3 normal = new(normals[i], normals[i + 1], normals[i + 2]);
            normal = normal.LengthSquared() > 1e-12f ? Vector3.Normalize(normal) : Vector3.UnitY;
            (unit[i], unit[i + 1], unit[i + 2]) = (normal.X, normal.Y, normal.Z);
        }

        return unit;
    }
}
