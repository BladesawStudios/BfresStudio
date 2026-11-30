using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>The object a glTF file animates in place of what glTF cannot: a mesh nothing is seen of, with a shape key for each material and visibility value the written clips drive.</summary>
/// <remarks>
/// Each shape key rests at the value the model itself has, so an animation that leaves one alone leaves the value alone. In a tool the keys are sliders that can be read and keyed like any other; changing
/// one changes nothing that is seen there. A slider stands for the <see cref="GltfRange"/> that holds all the written clips take its value to.
/// </remarks>
internal sealed class GltfCarrier
{
    public const string Name = "Material Values";

    private readonly List<GltfValue> _values = [];
    private readonly Dictionary<GltfValue, int> _places = [];
    private readonly ModelData _model;
    private readonly GltfRange[] _ranges;

    public GltfCarrier(ModelData model, IReadOnlyList<AnimationClip> clips)
    {
        _model = model;
        foreach (AnimationClip clip in clips)
            foreach (GltfValue value in Driven(clip))
                if (_places.TryAdd(value, _values.Count)) _values.Add(value);
        _ranges = Ranges(clips);
    }

    public IReadOnlyList<GltfValue> Values => _values;

    // The values a clip drives. A sampler whose texture a clip changes has a value for each texture the clip picks from.
    public static IEnumerable<GltfValue> Driven(AnimationClip clip) => clip switch
    {
        MaterialClip material => material.Tracks.SelectMany(track => Driven(material, track)),
        VisibilityClip visibility => visibility.Tracks.Select(t => new GltfBoneShown(t.Bone)),
        _ => [],
    };

    private static IEnumerable<GltfValue> Driven(MaterialClip clip, MaterialTrack track)
    {
        foreach (ParamTrack param in track.Params)
            foreach (ParamCurve curve in param.Curves)
                yield return new GltfParamValue(track.Material, param.Param, param.IsTextureMatrix, curve.Offset, curve.Integer);
        foreach (PatternTrack pattern in track.Patterns)
            foreach (int index in pattern.Texture.Keys.Select(k => (int)MathF.Round(k.Value)).Distinct().Order())
                if ((uint)index < (uint)clip.Textures.Count) yield return new GltfPatternValue(track.Material, pattern.Sampler, clip.Textures[index]);
        if (track.Visibility is not null) yield return new GltfMaterialShown(track.Material);
    }

    // The value the model itself has.
    public static float Rest(ModelData model, GltfValue value)
    {
        MaterialData? Material(string name) => model.Materials.FirstOrDefault(m => m.Name == name);
        return value switch
        {
            GltfParamValue p => Material(p.Material) is { } material ? MaterialValues.Of(material, p.Param, p.Matrix, p.Offset) : 0f,
            GltfPatternValue p => Material(p.Material)?.Textures.Any(t => t.Sampler == p.Sampler && t.Texture == p.Texture) == true ? 1f : 0f,
            GltfMaterialShown p => Material(p.Material)?.Visible == false ? 0f : 1f,
            GltfBoneShown p => model.Skeleton.FirstOrDefault(b => b.Name == p.Bone)?.Visible == false ? 0f : 1f,
            _ => 0f,
        };
    }

    // Whether a clip holds every value it drives where the model has it.
    public static bool Rests(ModelData model, AnimationClip clip)
    {
        GltfCarrier carrier = new(model, [clip]);
        float[] now = new float[carrier._values.Count];
        for (int frame = 0; frame <= clip.FrameCount; frame++)
        {
            carrier.Sample([clip], frame, now);
            for (int i = 0; i < now.Length; i++)
                if (MathF.Abs(now[i] - Rest(model, carrier._values[i])) > 1e-5f * carrier._ranges[i].Span) return false;
        }

        return true;
    }

    // Adds the mesh and its node, and returns the node's number, or null where there is nothing to carry. The mesh is one triangle of no size.
    public int? Write(GltfBuilder builder, JsonObject root, JsonArray nodes, JsonArray roots)
    {
        if (_values.Count == 0) return null;
        int still = builder.Floats(new float[9], "VEC3", bounds: true, GltfBuilder.VertexData);
        JsonObject primitive = new()
        {
            ["attributes"] = new JsonObject { ["POSITION"] = still },
            ["targets"] = new JsonArray([.. _values.Select(_ => (JsonNode)new JsonObject { ["POSITION"] = still })]),
        };
        if (root["meshes"] is not JsonArray meshes) root["meshes"] = meshes = [];
        meshes.Add(new JsonObject
        {
            ["name"] = Name,
            ["primitives"] = new JsonArray(primitive),
            ["weights"] = new JsonArray([.. _values.Select((v, i) => (JsonNode)_ranges[i].Slider(Rest(_model, v)))]),
            ["extras"] = new JsonObject { ["targetNames"] = new JsonArray([.. _values.Select((v, i) => (JsonNode)GltfValueNames.Encode(v, _ranges[i]))]) },
        });
        roots.Add(nodes.Count);
        nodes.Add(new JsonObject { ["name"] = Name, ["mesh"] = meshes.Count - 1 });
        return nodes.Count - 1;
    }

    // Where every slider stands at a frame of the clips, in the order the shape keys come.
    public void Sliders(IReadOnlyList<AnimationClip> clips, float frame, Span<float> into)
    {
        Sample(clips, frame, into);
        for (int i = 0; i < _values.Count; i++) into[i] = _ranges[i].Slider(into[i]);
    }

    private GltfRange[] Ranges(IReadOnlyList<AnimationClip> clips)
    {
        float[] least = [.. _values.Select(v => Rest(_model, v))], most = [.. least], now = new float[_values.Count];
        foreach (GltfTake take in GltfTake.Of(clips))
            for (int frame = 0; frame <= take.FrameCount; frame++)
            {
                Sample(take.Clips, frame, now);
                for (int i = 0; i < now.Length; i++) (least[i], most[i]) = (MathF.Min(least[i], now[i]), MathF.Max(most[i], now[i]));
            }

        return [.. least.Select((low, i) => GltfRange.Around(low, most[i]))];
    }

    // Every value at a frame as the clips have it. A value no clip drives rests.
    private void Sample(IReadOnlyList<AnimationClip> clips, float frame, Span<float> into)
    {
        for (int i = 0; i < _values.Count; i++) into[i] = Rest(_model, _values[i]);
        foreach (AnimationClip clip in clips)
            if (clip is MaterialClip material)
                foreach (MaterialTrack track in material.Tracks) Sample(material, track, frame, into);
            else if (clip is VisibilityClip visibility)
                foreach (BoneVisibilityTrack track in visibility.Tracks) Put(into, new GltfBoneShown(track.Bone), track.Visible.IsOn(frame) ? 1f : 0f);
    }

    private void Sample(MaterialClip clip, MaterialTrack track, float frame, Span<float> into)
    {
        foreach (ParamTrack param in track.Params)
            foreach (ParamCurve curve in param.Curves)
                Put(into, new GltfParamValue(track.Material, param.Param, param.IsTextureMatrix, curve.Offset, curve.Integer), curve.Curve.At(frame));
        foreach (PatternTrack pattern in track.Patterns)
        {
            int chosen = (int)MathF.Round(pattern.Texture.At(frame));
            if ((uint)chosen >= (uint)clip.Textures.Count) continue;
            for (int i = 0; i < _values.Count; i++)
                if (_values[i] is GltfPatternValue value && value.Material == track.Material && value.Sampler == pattern.Sampler) into[i] = value.Texture == clip.Textures[chosen] ? 1f : 0f;
        }

        if (track.Visibility is { } visible) Put(into, new GltfMaterialShown(track.Material), visible.IsOn(frame) ? 1f : 0f);
    }

    private void Put(Span<float> into, GltfValue value, float now)
    {
        if (_places.TryGetValue(value, out int at)) into[at] = now;
    }
}
