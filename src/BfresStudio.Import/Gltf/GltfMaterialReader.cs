namespace BfresStudio.Import;

/// <summary>Makes a material clip and a bone visibility clip of what a glTF animation does to the values that travel as shape keys.</summary>
/// <remarks>
/// Values differing from the model or the replaced clip get curves. A sampler shows the texture whose value is highest and at least half, else holds. Other clips' values are skipped, and unchanged
/// materials and bones keep the clip's track.
/// </remarks>
internal static class GltfMaterialReader
{
    // unchanged says whether the file matches the replaced clip for a material.
    public static MaterialClip? Materials(IReadOnlyList<GltfSeries> series, ModelDocument document, ModelData model, MaterialClip? like, string name, Func<string, bool> unchanged)
    {
        List<string> textures = [.. like?.Textures ?? []];
        Dictionary<string, (List<GltfSeries> Params, List<GltfSeries> Patterns, List<GltfSeries> Shown)> materials = new(StringComparer.Ordinal);
        foreach (string material in like?.Tracks.Select(t => t.Material) ?? []) materials.TryAdd(material, ([], [], []));
        foreach (GltfSeries one in series)
        {
            string? material = GltfValue.MaterialOf(one.Value);
            if (material is null || !materials.ContainsKey(material) && model.Materials.All(m => m.Name != material)) continue;
            if (!materials.TryGetValue(material, out var held)) materials[material] = held = ([], [], []);
            (one.Value is GltfParamValue ? held.Params : one.Value is GltfPatternValue ? held.Patterns : held.Shown).Add(one);
        }

        List<MaterialTrack> tracks = [];
        foreach ((string material, var held) in materials)
        {
            MaterialTrack? before = like?.Tracks.FirstOrDefault(t => t.Material == material);
            if (unchanged(material))
            {
                if (before is not null) tracks.Add(before);
                continue;
            }

            ParamTrack[] parameters = [.. held.Params.GroupBy(s => ((GltfParamValue)s.Value).Param).Select(g => Param(g.Key, g, before)).OfType<ParamTrack>()];
            PatternTrack[] patterns = [.. held.Patterns.GroupBy(s => ((GltfPatternValue)s.Value).Sampler).Select(g => Pattern(g.Key, g, model, material, before, textures)).OfType<PatternTrack>()];
            Curve? shown = held.Shown.Count > 0 ? Shown(held.Shown[^1], before?.Visibility is not null) : null;
            if (parameters.Length > 0 || patterns.Length > 0 || shown is not null) tracks.Add(new MaterialTrack(material, parameters, patterns, shown));
        }

        if (tracks.Count == 0) return null;
        List<TextureImage> images = [.. (like?.Images ?? []).Concat(document.Images?.Where(i => textures.Contains(i.Name)) ?? []).DistinctBy(i => i.Name)];
        return new MaterialClip(name, series.Max(s => s.Frames.Length) - 1, like?.Loop ?? false, tracks) { Textures = textures, Images = images };
    }

    // unchanged says whether the file matches the replaced clip for a bone.
    public static VisibilityClip? Bones(IReadOnlyList<GltfSeries> series, VisibilityClip? like, string name, Func<string, bool> unchanged)
    {
        List<BoneVisibilityTrack> tracks = [];
        foreach (GltfSeries one in series)
        {
            if (one.Value is not GltfBoneShown bone) continue;
            BoneVisibilityTrack? before = like?.Tracks.FirstOrDefault(t => t.Bone == bone.Bone);
            if (unchanged(bone.Bone))
            {
                if (before is not null) tracks.Add(before);
            }
            else if (Shown(one, before is not null) is { } curve) tracks.Add(new BoneVisibilityTrack(bone.Bone, curve));
        }

        return tracks.Count == 0 ? null : new VisibilityClip(name, series.Max(s => s.Frames.Length) - 1, like?.Loop ?? false, tracks);
    }

    private static ParamTrack? Param(string param, IEnumerable<GltfSeries> series, MaterialTrack? before)
    {
        ParamTrack? old = before?.Params.FirstOrDefault(p => p.Param == param);
        List<ParamCurve> curves = [];
        foreach (GltfSeries one in series.OrderBy(s => ((GltfParamValue)s.Value).Offset))
        {
            GltfParamValue value = (GltfParamValue)one.Value;
            ParamCurve? had = old?.Curves.FirstOrDefault(c => c.Offset == value.Offset);
            if (had is null && !one.Moves) continue;
            curves.Add(new ParamCurve(value.Offset, Fitted(one, value.Integer, had?.Curve), value.Integer));
        }

        return curves.Count == 0 ? null : new ParamTrack(param, curves);
    }

    private static Curve Fitted(GltfSeries series, bool integer, Curve? had)
    {
        float[] samples = integer ? [.. series.Frames.Select(v => MathF.Round(v))] : series.Frames;
        float tolerance = MathF.Max(series.Exact, (samples.Max() - samples.Min()) * 5e-4f);
        if (CurveFit.IsConstant(samples, series.Exact)) return Curve.Constant(samples[0]);
        return integer || series.Stepped || had is { Shape: CurveShape.Step, Keys.Count: > 1 } ? CurveFit.Stepped(samples) : CurveFit.Smooth(samples, tolerance);
    }

    // A newly picked texture joins textures.
    private static PatternTrack? Pattern(string sampler, IEnumerable<GltfSeries> series, ModelData model, string material, MaterialTrack? before, List<string> textures)
    {
        List<GltfSeries> choices = [.. series];
        string? own = model.Materials.FirstOrDefault(m => m.Name == material)?.Textures.FirstOrDefault(t => t.Sampler == sampler)?.Texture;
        string? chosen = own;
        List<float> picks = [];
        bool changes = before?.Patterns.Any(p => p.Sampler == sampler) == true;
        for (int f = 0; f < choices.Max(c => c.Frames.Length); f++)
        {
            GltfSeries? best = choices.Where(c => f < c.Frames.Length && c.Frames[f] >= 0.5f).MaxBy(c => c.Frames[f]);
            chosen = best is null ? chosen ?? ((GltfPatternValue)choices[0].Value).Texture : ((GltfPatternValue)best.Value).Texture;
            changes |= chosen != own;
            if (!textures.Contains(chosen)) textures.Add(chosen);
            picks.Add(textures.IndexOf(chosen));
        }

        if (!changes) return null;
        return new PatternTrack(sampler, CurveFit.IsConstant(picks, 0f) ? Curve.Constant(picks[0]) : CurveFit.Stepped(picks));
    }

    private static Curve? Shown(GltfSeries series, bool had)
    {
        float[] samples = [.. series.Frames.Select(v => v >= 0.5f ? 1f : 0f)];
        if (!had && samples.All(v => v == (series.Rest >= 0.5f ? 1f : 0f))) return null;
        return CurveFit.IsConstant(samples, 0f) ? Curve.Constant(samples[0]) : CurveFit.Stepped(samples);
    }
}
