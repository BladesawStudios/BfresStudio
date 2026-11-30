using System.Numerics;

namespace BfresStudio.Import;

/// <summary>Where a glTF animation puts a model's bones, at times of the caller's choosing, each as a transform within the model's own parent bone, as the game takes it.</summary>
/// <remarks>
/// A bone is found in the file by its name, among the joints first. Where the file hangs it as the model does, its transform is read as it is; where it hangs elsewhere, or under something that is itself
/// moved or turned, the transform is worked out from where both stand. Segment scale compensation is put back. A bone the file does not have is null in <see cref="Frames"/>.
/// </remarks>
internal sealed class GltfBoneMotion
{
    private readonly GltfScene _scene;
    private readonly Dictionary<(int Node, string Path), GltfSampler> _moved;
    private readonly ModelData _model;
    private readonly SkeletalClip? _like;
    private readonly float _start;
    // The bones, each after the one it hangs from.
    private readonly int[] _order;
    private readonly bool _straight;

    private GltfBoneMotion(GltfScene scene, Dictionary<(int, string), GltfSampler> moved, ModelData model, SkeletalClip? like, float start, int[] nodes, float[] keys)
    {
        (_scene, _moved, _model, _like, _start, Nodes, Keys) = (scene, moved, model, like, start, nodes, keys);
        _order = [.. Enumerable.Range(0, nodes.Length).OrderBy(b => Depth(model, b))];
        Frames = new BonePose[]?[nodes.Length];
    }

    private GltfBoneMotion(GltfBoneMotion of, BonePose[]?[] frames, bool straight)
    {
        (_scene, _moved, _model, _like, _start, _order, Nodes, Keys) = (of._scene, of._moved, of._model, of._like, of._start, of._order, of.Nodes, of.Keys);
        (Frames, _straight) = (frames, straight);
    }

    // For each bone, the file's node for it, or -1.
    public int[] Nodes { get; }

    // The times of the keys that move the bones, in seconds from the animation's start.
    public float[] Keys { get; }

    // Each bone's pose at every frame of the game, once they are given.
    public BonePose[]?[] Frames { get; }

    // Null where the animation moves none of the model's bones, nor anything they hang from.
    public static GltfBoneMotion? Read(GltfScene scene, GltfAnimation animation, ModelData model, SkeletalClip? like, float start)
    {
        Dictionary<(int, string), GltfSampler> moved = [];
        foreach (GltfChannel channel in animation.Channels)
            if (channel.Path != "weights") moved[(channel.Node, channel.Path)] = channel.Sampler;
        int[] nodes = Match(scene, model, moved.Keys.Select(k => k.Item1).ToHashSet());
        HashSet<int> above = [.. nodes.Where(n => n >= 0).SelectMany(n => Chain(scene, n))];
        GltfSampler[] used = [.. moved.Where(m => above.Contains(m.Key.Item1)).Select(m => m.Value)];
        if (used.Length == 0) return null;
        float[] keys = [.. used.SelectMany(s => s.Times).Select(t => t - start).Distinct()];
        return new GltfBoneMotion(scene, moved, model, like, start, nodes, keys);
    }

    // The same motion with rotations that go straight from the numbers of one key to those of the next, as Blender turns between keys.
    public GltfBoneMotion Straight => new(this, Frames, true);

    public GltfBoneMotion With(BonePose[]?[] frames) => new(this, frames, _straight);

    // Each bone's pose at each of the times, in seconds from the start; null for a bone the file does not have.
    public BonePose[]?[] At(IReadOnlyList<float> seconds)
    {
        BonePose[]?[] poses = [.. Nodes.Select(n => n < 0 ? null : new BonePose[seconds.Count])];
        for (int i = 0; i < seconds.Count; i++) Pose(poses, i, _start + seconds[i]);
        return poses;
    }

    private static int[] Match(GltfScene scene, ModelData model, HashSet<int> moved)
    {
        // Of nodes sharing a name, a joint comes before one that is not, and one the animation moves before one it leaves.
        ILookup<string, int> named = Enumerable.Range(0, scene.Nodes.Count).Where(i => scene.Nodes[i].Joint || scene.Nodes[i].Mesh < 0)
            .OrderByDescending(i => scene.Nodes[i].Joint).ThenByDescending(moved.Contains).ToLookup(i => scene.Nodes[i].Name, StringComparer.Ordinal);
        return [.. model.Skeleton.Select(b => named[b.Name].Select(i => (int?)i).FirstOrDefault() ?? -1)];
    }

    // A node and those above it.
    private static IEnumerable<int> Chain(GltfScene scene, int node)
    {
        for (int steps = 0; node >= 0 && steps <= scene.Nodes.Count; node = scene.Nodes[node].Parent, steps++) yield return node;
    }

    private static int Depth(ModelData model, int bone)
    {
        int depth = 0;
        for (int at = bone; depth <= model.Skeleton.Count && model.Skeleton[at].Parent is var p && p >= 0 && p < model.Skeleton.Count && p != at; at = p) depth++;
        return depth;
    }

    private void Pose(BonePose[]?[] poses, int index, float time)
    {
        foreach (int b in _order)
        {
            if (poses[b] is not { } into) continue;
            BoneData bone = _model.Skeleton[b];
            int parent = bone.Parent >= 0 && bone.Parent < _model.Skeleton.Count && bone.Parent != b ? bone.Parent : -1;
            (Vector3 scale, Quaternion rotation, Vector3 position) = Within(Nodes[b], parent < 0 ? -1 : Nodes[parent], parent >= 0, time);
            bool compensate = _like?.Tracks.FirstOrDefault(t => t.Bone == bone.Name)?.Compensate ?? bone.Compensate;
            BonePose pose = new(scale, BoneRotation.Of(rotation), position, compensate);
            if (GltfBonePose.Compensates(_model, pose, parent))
            {
                Vector3 under = poses[parent]?[index].Scale ?? _model.Skeleton[parent].Scale;
                pose = pose with { Scale = GltfBonePose.Multiply(scale, under), Position = GltfBonePose.Multiply(position, under) };
            }

            into[index] = _model.Scaling == BoneScaling.None ? pose with { Scale = bone.Scale } : pose;
        }
    }

    // A node's transform within the node that stands for the model's parent bone (or within the model, for a bone without one).
    private (Vector3, Quaternion, Vector3) Within(int node, int parent, bool hasParent, float time)
    {
        int above = _scene.Nodes[node].Parent;
        bool asModel = hasParent ? parent < 0 || above == parent : Chain(_scene, above).All(n => Still(n));
        if (asModel) return Local(node, time);
        Matrix4x4 within = World(node, time);
        if (hasParent && Matrix4x4.Invert(World(parent, time), out Matrix4x4 back)) within *= back;
        return Matrix4x4.Decompose(within, out Vector3 scale, out Quaternion rotation, out Vector3 position) ? (scale, rotation, position) : Local(node, time);
    }

    // True for a node that changes nothing below it.
    private bool Still(int node)
    {
        GltfNode n = _scene.Nodes[node];
        return !_moved.Keys.Any(k => k.Node == node) && n.Position.Length() < 1e-6f && (n.Scale - Vector3.One).Length() < 1e-6f && MathF.Abs(n.Rotation.W) > 0.999999f;
    }

    private Matrix4x4 World(int node, float time) => Chain(_scene, node).Aggregate(Matrix4x4.Identity, (world, n) =>
    {
        (Vector3 scale, Quaternion rotation, Vector3 position) = Local(n, time);
        return world * GltfBonePose.Matrix(scale, rotation, position);
    });

    private (Vector3, Quaternion, Vector3) Local(int node, float time)
    {
        GltfNode n = _scene.Nodes[node];
        Span<float> v = stackalloc float[4];
        Vector3 scale = n.Scale, position = n.Position;
        Quaternion rotation = n.Rotation;
        if (_moved.TryGetValue((node, "translation"), out GltfSampler? t) && t.Width == 3)
        {
            t.At(time, v);
            position = new Vector3(v[0], v[1], v[2]);
        }

        if (_moved.TryGetValue((node, "scale"), out GltfSampler? s) && s.Width == 3)
        {
            s.At(time, v);
            scale = new Vector3(v[0], v[1], v[2]);
        }

        if (_moved.TryGetValue((node, "rotation"), out GltfSampler? r))
        {
            r.At(time, v, _straight);
            rotation = Quaternion.Normalize(new Quaternion(v[0], v[1], v[2], v[3]));
        }

        return (scale, rotation, position);
    }
}
