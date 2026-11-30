namespace BfresStudio.Import;

/// <summary>A value glTF carries as a shape key, at each of the times an animation was read at.</summary>
/// <remarks><see cref="Stepped"/> says the file holds the value from one time to the next, and <see cref="Span"/> how much of the value the whole of the slider is, which its accuracy goes with.</remarks>
internal sealed record GltfSeries(GltfValue Value, float[] Frames, float Rest, bool Stepped, float Span = 1f)
{
    // How close two readings of the value count as one.
    public float Exact => 1e-5f * Span;

    // Whether the animation takes the value from where the model has it.
    public bool Moves => Frames.Any(v => MathF.Abs(v - Rest) > Exact);
}

/// <summary>What a glTF animation does to the values that travel as shape keys.</summary>
/// <remarks>
/// A shape key stands for the value its name says, over the range it says; a name that says none, on an object an animation moves, is counted as unknown. Where more than one object has a key of a name, the last the animation
/// moves is the one heard.
/// </remarks>
internal static class GltfValueMotion
{
    // The times of the keys that drive values, in seconds from the animation's start.
    public static float[] Keys(GltfScene scene, GltfAnimation animation, float start) => [.. Driving(scene, animation).SelectMany(c => c.Sampler.Times).Select(t => t - start).Distinct()];

    // known holds, by the names they are written as, the values the model and the clip being replaced could have. The values are read at the times given, in seconds from the start.
    public static List<GltfSeries> Read(GltfScene scene, GltfAnimation animation, ModelData model, IReadOnlyDictionary<string, GltfValue> known, float start, IReadOnlyList<float> seconds, ISet<string> unknown)
    {
        int frames = seconds.Count;
        Dictionary<GltfValue, GltfSeries> series = [];
        foreach (GltfChannel channel in Driving(scene, animation))
        {
            IReadOnlyList<string> targets = scene.Nodes[channel.Node].Targets;
            float[] sampled = new float[frames * targets.Count];
            for (int f = 0; f < frames; f++) channel.Sampler.At(start + seconds[f], sampled.AsSpan(f * targets.Count, targets.Count));
            for (int t = 0; t < targets.Count; t++)
            {
                if (GltfValueNames.Decode(targets[t], known) is not var (value, range))
                {
                    unknown.Add(targets[t]);
                    continue;
                }

                float[] own = new float[frames];
                for (int f = 0; f < frames; f++) own[f] = range.Value(sampled[f * targets.Count + t]);
                series[value] = new GltfSeries(value, own, GltfCarrier.Rest(model, value), channel.Sampler.Stepped, range.Span);
            }
        }

        return [.. series.Values];
    }

    private static IEnumerable<GltfChannel> Driving(GltfScene scene, GltfAnimation animation) =>
        animation.Channels.Where(c => c.Path == "weights" && scene.Nodes[c.Node].Targets.Count == c.Sampler.Width);

    // An index of the values there could be for a model and a clip.
    public static Dictionary<string, GltfValue> Known(ModelData model, IEnumerable<AnimationClip> like)
    {
        IEnumerable<GltfValue> own = model.Materials.SelectMany(m => Of(m, model.Materials.SelectMany(x => x.Textures).Select(t => t.Texture)));
        return GltfValueNames.Index(own.Concat(model.Skeleton.Select(b => new GltfBoneShown(b.Name))).Concat(like.SelectMany(GltfCarrier.Driven)));
    }

    private static IEnumerable<GltfValue> Of(MaterialData material, IEnumerable<string> textures)
    {
        yield return new GltfMaterialShown(material.Name);
        foreach (var param in material.Params ?? [])
        {
            bool matrix = material.Turns?.Any(t => t.Key == param.Key) == true;
            foreach (int offset in matrix ? [0, 4, 8, 12, 16, 20] : new[] { 0, 4, 8, 12 })
                yield return new GltfParamValue(material.Name, param.Key, matrix, offset, matrix && offset == 0);
        }

        foreach (MaterialTexture sampler in material.Textures)
            foreach (string texture in textures.Distinct())
                yield return new GltfPatternValue(material.Name, sampler.Sampler, texture);
    }
}
