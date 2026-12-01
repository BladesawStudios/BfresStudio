using System.Numerics;
using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>One node of a glTF file: where it hangs, its transform at rest, whether a skin makes a joint of it, its mesh and skin, and the shape keys of the mesh with their values at rest.</summary>
/// <remarks><see cref="Parent"/> is the number of the node above, <see cref="Mesh"/> of its mesh and <see cref="Skin"/> of the skin that moves it, each -1 where there is none.</remarks>
internal sealed record GltfNode(string Name, int Parent, Vector3 Scale, Quaternion Rotation, Vector3 Position, bool Joint, int Mesh, int Skin, IReadOnlyList<string> Targets, float[] Weights);

/// <summary>One thing an animation of a glTF file moves: a node, which of its properties, and the property over time.</summary>
/// <remarks><see cref="Path"/> is glTF's word for the property.</remarks>
internal sealed record GltfChannel(int Node, string Path, GltfSampler Sampler);

/// <summary>One animation of a glTF file.</summary>
/// <remarks>Its times are in seconds.</remarks>
internal sealed record GltfAnimation(string Name, IReadOnlyList<GltfChannel> Channels);

/// <summary>The nodes and animations of a glTF file.</summary>
/// <remarks>A channel of an extension, or one that points at no node, is left out.</remarks>
internal sealed record GltfScene(IReadOnlyList<GltfNode> Nodes, IReadOnlyList<GltfAnimation> Animations)
{
    public static GltfScene Read(GltfFile file)
    {
        IReadOnlyList<GltfNode> nodes = Hierarchy(file);
        return new GltfScene(nodes, [.. file.List("animations").Select((a, i) => Animation(file, a as JsonObject ?? [], i, nodes.Count))]);
    }

    // Enough for reading a model.
    public static IReadOnlyList<GltfNode> Hierarchy(GltfFile file)
    {
        JsonArray nodes = file.List("nodes"), meshes = file.List("meshes");
        int[] parents = [.. Enumerable.Repeat(-1, nodes.Count)];
        for (int i = 0; i < nodes.Count; i++)
            foreach (JsonNode? child in nodes[i]?["children"] as JsonArray ?? [])
                if (child?.GetValue<int>() is { } at && (uint)at < (uint)nodes.Count && at != i) parents[at] = i;
        if (Enumerable.Range(0, parents.Length).Any(i => Loops(parents, i))) throw new FormatException("The file's nodes hang from each other in a circle.");
        HashSet<int> joints = [.. file.List("skins").SelectMany(s => s?["joints"] as JsonArray ?? []).Select(j => j!.GetValue<int>())];
        return [.. nodes.Select((n, i) => Node(n as JsonObject ?? [], parents[i], joints.Contains(i), meshes))];
    }

    private static bool Loops(int[] parents, int node)
    {
        int steps = 0;
        for (int at = parents[node]; at >= 0; at = parents[at])
            if (++steps > parents.Length) return true;
        return false;
    }

    private static GltfNode Node(JsonObject node, int parent, bool joint, JsonArray meshes)
    {
        float[] Numbers(JsonNode? list, params float[] otherwise) => list is JsonArray a && a.Count >= otherwise.Length ? [.. a.Select(v => v!.GetValue<float>())] : otherwise;
        float[] t = Numbers(node["translation"], 0f, 0f, 0f), r = Numbers(node["rotation"], 0f, 0f, 0f, 1f), s = Numbers(node["scale"], 1f, 1f, 1f);
        (Vector3 scale, Quaternion rotation, Vector3 position) = (new Vector3(s[0], s[1], s[2]), new Quaternion(r[0], r[1], r[2], r[3]), new Vector3(t[0], t[1], t[2]));
        if (node["matrix"] is JsonArray { Count: 16 } m)
        {
            float[] v = Numbers(m);
            Matrix4x4 matrix = new(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10], v[11], v[12], v[13], v[14], v[15]);
            Matrix4x4.Decompose(matrix, out scale, out rotation, out position);
        }

        int held = node["mesh"]?.GetValue<int>() is { } at && (uint)at < (uint)meshes.Count && meshes[at] is JsonObject ? at : -1;
        JsonObject? mesh = held >= 0 ? (JsonObject)meshes[held]! : null;
        JsonNode? names = mesh?["extras"]?["targetNames"] ?? mesh?["primitives"]?[0]?["extras"]?["targetNames"];
        string[] targets = [.. (names as JsonArray ?? []).Select(n => n?.GetValue<string>() ?? "")];
        float[] weights = Numbers(node["weights"] ?? mesh?["weights"]);
        return new GltfNode(node["name"]?.GetValue<string>() ?? "", parent, scale, rotation, position, joint, held, node["skin"]?.GetValue<int>() ?? -1, targets, weights);
    }

    private static GltfAnimation Animation(GltfFile file, JsonObject animation, int index, int nodes)
    {
        JsonArray samplers = animation["samplers"] as JsonArray ?? [];
        List<GltfChannel> channels = [];
        foreach (JsonNode? channel in animation["channels"] as JsonArray ?? [])
        {
            if (channel?["target"]?["node"]?.GetValue<int>() is not { } node || (uint)node >= (uint)nodes) continue;
            string path = channel["target"]!["path"]?.GetValue<string>() ?? "";
            int at = channel["sampler"]?.GetValue<int>() ?? -1;
            if ((uint)at >= (uint)samplers.Count || path is not ("translation" or "rotation" or "scale" or "weights")) continue;
            float[] times = file.Floats(samplers[at]!["input"]!.GetValue<int>()), values = file.Floats(samplers[at]!["output"]!.GetValue<int>());
            if (times.Length > 0) channels.Add(new GltfChannel(node, path, GltfSampler.Of(times, values, samplers[at]!["interpolation"]?.GetValue<string>(), path == "rotation")));
        }

        return new GltfAnimation(animation["name"]?.GetValue<string>() is { Length: > 0 } name ? name : $"Animation {index + 1}", channels);
    }
}
