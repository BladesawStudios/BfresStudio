using System.Numerics;

namespace BfresStudio.Import;

/// <summary>Where a glTF animation puts a model's bones, frame by frame, each as a transform within the model's own parent bone, as the game takes it.</summary>
/// <remarks>
/// A bone is found in the file by its name, among the joints first. Where the file hangs it as the model does, its transform is read as it is; where it hangs elsewhere, or under something that is itself
/// moved or turned, the transform is worked out from where both stand. Segment scale compensation is put back. A bone the file does not have is null in <see cref="Frames"/>.
/// </remarks>
internal sealed class GltfBoneMotion
{
    private readonly GltfScene _scene;
    private readonly Dictionary<(int Node, string Path), GltfSampler> _moved;

    private GltfBoneMotion(GltfScene scene, Dictionary<(int, string), GltfSampler> moved, int[] nodes, int frames)
    {
        (_scene, _moved, Nodes) = (scene, moved, nodes);
        Frames = [.. nodes.Select(n => n < 0 ? null : new BonePose[frames])];
    }

    // For each bone, the file's node for it, or -1.
    public int[] Nodes { get; }

    public BonePose[]?[] Frames { get; }

    // Null where the animation moves none of the model's bones, nor anything they hang from.
    public static GltfBoneMotion? Read(GltfScene scene, GltfAnimation animation, ModelData model, SkeletalClip? like, float start)
    {
        Dictionary<(int, string), GltfSampler> moved = [];
        foreach (GltfChannel channel in animation.Channels)
            if (channel.Path != "weights") moved[(channel.Node, channel.Path)] = channel.Sampler;
        int[] nodes = Match(scene, model, moved.Keys.Select(k => k.Item1).ToHashSet());
        HashSet<int> above = [.. nodes.Where(n => n >= 0).SelectMany(n => Chain(scene, n))];
        float[] ends = [.. moved.Where(m => above.Contains(m.Key.Item1)).Select(m => m.Value.Times[^1])];
        if (ends.Length == 0) return null;
        int frames = Math.Max(0, (int)MathF.Round((ends.Max() - start) * GltfAnimationWriter.FramesPerSecond)) + 1;
        GltfBoneMotion motion = new(scene, moved, nodes, frames);
        int[] order = [.. Enumerable.Range(0, nodes.Length).OrderBy(b => Depth(model, b))];
        for (int f = 0; f < frames; f++) motion.Frame(model, like, order, f, start + f / GltfAnimationWriter.FramesPerSecond);
        return motion;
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

    private void Frame(ModelData model, SkeletalClip? like, int[] order, int frame, float time)
    {
        foreach (int b in order)
        {
            if (Frames[b] is not { } into) continue;
            BoneData bone = model.Skeleton[b];
            int parent = bone.Parent >= 0 && bone.Parent < model.Skeleton.Count && bone.Parent != b ? bone.Parent : -1;
            (Vector3 scale, Quaternion rotation, Vector3 position) = Within(Nodes[b], parent < 0 ? -1 : Nodes[parent], parent >= 0, time);
            bool compensate = like?.Tracks.FirstOrDefault(t => t.Bone == bone.Name)?.Compensate ?? bone.Compensate;
            BonePose pose = new(scale, BoneRotation.Of(rotation), position, compensate);
            if (GltfBonePose.Compensates(model, pose, parent))
            {
                Vector3 under = Frames[parent]?[frame].Scale ?? model.Skeleton[parent].Scale;
                pose = pose with { Scale = GltfBonePose.Multiply(scale, under), Position = GltfBonePose.Multiply(position, under) };
            }

            into[frame] = model.Scaling == BoneScaling.None ? pose with { Scale = bone.Scale } : pose;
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
            r.At(time, v);
            rotation = Quaternion.Normalize(new Quaternion(v[0], v[1], v[2], v[3]));
        }

        return (scale, rotation, position);
    }
}
