using System.Numerics;
using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>Writes the animations of a glTF file: every frame of each clip, the bones' on their nodes and everything else on the shape keys of the carrier.</summary>
/// <remarks>
/// A frame is written at the time it plays in the game, at the rate given, never a fraction before it, which Blender would round down. A bone the clip moves has its position, rotation and scale written at every frame, and so has a bone that
/// compensates for the scale of one that moves. Rotations are quaternions, each on the side of the one before it.
/// </remarks>
internal sealed class GltfAnimationWriter(GltfBuilder builder, ModelData model, GltfCarrier carrier, int? carrierNode, float framesPerSecond)
{
    private readonly Dictionary<int, int> _times = [];
    private readonly HashSet<string> _inexact = new(StringComparer.Ordinal);

    // The bones written with a scale that is only close, because the scale they compensate for differs between the axes.
    public IReadOnlyCollection<string> Inexact => _inexact;

    // The animation, or null where the model has nothing the take's clips move.
    public JsonObject? Write(GltfTake take)
    {
        (JsonArray channels, JsonArray samplers) = ([], []);
        void Add(int node, string path, int output, bool stepped)
        {
            samplers.Add(new JsonObject { ["input"] = Times(take.FrameCount), ["output"] = output, ["interpolation"] = stepped ? "STEP" : "LINEAR" });
            channels.Add(new JsonObject { ["sampler"] = samplers.Count - 1, ["target"] = new JsonObject { ["node"] = node, ["path"] = path } });
        }

        if (take.Clips.OfType<SkeletalClip>().FirstOrDefault() is { } skeletal) Skeleton(skeletal, Add);
        List<AnimationClip> values = [.. take.Clips.Where(c => c is MaterialClip or VisibilityClip)];
        if (values.Count > 0 && carrierNode is { } node)
        {
            int count = carrier.Values.Count;
            float[] weights = new float[(take.FrameCount + 1) * count];
            for (int frame = 0; frame <= take.FrameCount; frame++) carrier.Sliders(values, frame, weights.AsSpan(frame * count, count));
            Add(node, "weights", builder.Floats(weights, "SCALAR"), values.All(c => c.Stepped));
        }

        return channels.Count == 0 ? null : new JsonObject { ["name"] = take.Name, ["channels"] = channels, ["samplers"] = samplers };
    }

    private int Times(int frames)
    {
        if (_times.TryGetValue(frames, out int made)) return made;
        float[] times = [.. Enumerable.Range(0, frames + 1).Select(f => Time(f, f == frames))];
        return _times[frames] = builder.Floats(times, "SCALAR", bounds: true);
    }

    // The seconds a frame is at. A program that works in frames takes them from the seconds as a float, so the time is one that gives the frame itself where there is one. Where there is none it is just short
    // of the frame, so that a held value starts on time, except for the last, which must not fall short of the clip's end.
    private float Time(int frame, bool last)
    {
        float time = frame / framesPerSecond, under = MathF.BitDecrement(time), over = MathF.BitIncrement(time);
        foreach (float near in new[] { time, under, over })
            if ((float)((double)near * framesPerSecond) == frame) return near;
        bool early = (double)time * framesPerSecond < frame;
        return last ? (early ? over : time) : (early ? time : under);
    }

    private void Skeleton(SkeletalClip clip, Action<int, string, int, bool> add)
    {
        Dictionary<string, BoneTrack> tracks = new(StringComparer.Ordinal);
        foreach (BoneTrack track in clip.Tracks) tracks[track.Bone] = track;
        int frames = clip.FrameCount + 1;
        for (int b = 0; b < model.Skeleton.Count; b++)
        {
            BoneData bone = model.Skeleton[b];
            BoneTrack? track = tracks.GetValueOrDefault(bone.Name);
            BoneData? parent = bone.Parent >= 0 && bone.Parent < model.Skeleton.Count ? model.Skeleton[bone.Parent] : null;
            BoneTrack? above = parent is null ? null : tracks.GetValueOrDefault(parent.Name);
            bool compensating = GltfBonePose.Compensates(model, SkeletonSampler.Pose(bone, track, 0f), bone.Parent);
            if (track is null && !(compensating && above is not null)) continue;
            float[] positions = new float[frames * 3], rotations = new float[frames * 4], scales = new float[frames * 3];
            Quaternion before = Quaternion.Identity;
            for (int f = 0; f < frames; f++)
            {
                BonePose pose = SkeletonSampler.Pose(bone, track, f);
                Vector3 under = compensating ? SkeletonSampler.Pose(parent!, above, f).Scale : Vector3.One;
                if (!GltfBonePose.Uniform(under) && pose.Rotation.Quaternion != Quaternion.Identity) _inexact.Add(bone.Name);
                (Vector3 scale, Quaternion rotation, Vector3 position) = GltfBonePose.ToGltf(model, pose, under);
                if (f > 0 && Quaternion.Dot(rotation, before) < 0f) rotation = Quaternion.Negate(rotation);
                before = rotation;
                position.CopyTo(positions, f * 3);
                (rotations[f * 4], rotations[f * 4 + 1], rotations[f * 4 + 2], rotations[f * 4 + 3]) = (rotation.X, rotation.Y, rotation.Z, rotation.W);
                scale.CopyTo(scales, f * 3);
            }

            add(b, "translation", builder.Floats(positions, "VEC3"), false);
            add(b, "rotation", builder.Floats(rotations, "VEC4"), false);
            add(b, "scale", builder.Floats(scales, "VEC3"), false);
        }
    }
}
