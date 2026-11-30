using System.Numerics;

namespace BfresStudio.Import;

/// <summary>The bones of a glTF file's nodes, and where every node stands at rest in the file's own space.</summary>
/// <remarks>
/// A bone is a joint of a skin, a node between two joints, or a node with no mesh that hangs from a joint. The nodes above the bones, such as the object a tool makes of an armature, are not bones,
/// but their transforms are in the bones' places. Parents come before their children, and otherwise the bones keep the order of their nodes.
/// </remarks>
internal sealed class GltfSkeleton
{
    private readonly IReadOnlyList<GltfNode> _nodes;
    private readonly Dictionary<int, int> _bones = [];

    private GltfSkeleton(IReadOnlyList<GltfNode> nodes) => (_nodes, World) = (nodes, Worlds(nodes));

    public List<ImportedBone> Bones { get; } = [];

    public Matrix4x4[] World { get; }

    // The bone of a node, or of the nearest node above it that has one; -1 where there is none.
    public int At(int node)
    {
        for (int at = node, depth = 0; at >= 0 && depth <= _nodes.Count; at = _nodes[at].Parent, depth++)
            if (_bones.TryGetValue(at, out int bone)) return bone;
        return -1;
    }

    public static GltfSkeleton Read(IReadOnlyList<GltfNode> nodes, ImportSpace space)
    {
        GltfSkeleton skeleton = new(nodes);
        bool[] under = [.. nodes.Select((_, i) => Above(nodes, i).Any(a => nodes[a].Joint))];
        HashSet<int> over = [.. Enumerable.Range(0, nodes.Count).Where(i => nodes[i].Joint).SelectMany(i => Above(nodes, i))];
        HashSet<int> wanted = [.. Enumerable.Range(0, nodes.Count).Where(i => nodes[i].Joint || (under[i] && (nodes[i].Mesh < 0 || over.Contains(i))))];
        foreach (int node in wanted.Order()) skeleton.Add(node, wanted, space);
        return skeleton;
    }

    private void Add(int node, HashSet<int> wanted, ImportSpace space)
    {
        if (_bones.ContainsKey(node)) return;
        int above = Above(_nodes, node).Where(wanted.Contains).DefaultIfEmpty(-1).First();
        if (above >= 0) Add(above, wanted, space);
        int parent = above >= 0 && _bones.TryGetValue(above, out int at) ? at : -1;
        string name = _nodes[node].Name.Length > 0 ? _nodes[node].Name : $"Bone {node}";
        _bones[node] = Bones.Count;
        Bones.Add(ImportedBone.At(name, parent, space.ToGame(World[node]), parent < 0 ? Matrix4x4.Identity : Bones[parent].BindWorld));
    }

    // The nodes above a node, nearest first. A file whose nodes hang from each other in a circle is cut off.
    private static IEnumerable<int> Above(IReadOnlyList<GltfNode> nodes, int node)
    {
        for (int at = nodes[node].Parent, depth = 0; at >= 0 && at != node && depth < nodes.Count; at = nodes[at].Parent, depth++) yield return at;
    }

    private static Matrix4x4[] Worlds(IReadOnlyList<GltfNode> nodes)
    {
        Matrix4x4 Local(int i) => GltfBonePose.Matrix(nodes[i].Scale, nodes[i].Rotation, nodes[i].Position);
        return [.. nodes.Select((_, i) => Above(nodes, i).Aggregate(Local(i), (world, parent) => world * Local(parent)))];
    }
}
