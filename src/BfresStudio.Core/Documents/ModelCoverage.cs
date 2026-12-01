namespace BfresStudio;

/// <summary>What of one model a preparation for the game's renderer holds, by name: its shapes, its materials and its skeleton.</summary>
/// <remarks>Shapes and materials are found by name, and a material counts as the same while its shader, options, textures, number of parameters, render info and source are.</remarks>
public sealed record ModelCoverage(string Name, Dictionary<string, (int Vertices, string Material)> Shapes, Dictionary<string, string> Materials, string Skeleton)
{
    public static ModelCoverage Of(ModelData model) => new(
        model.Name,
        model.Shapes.GroupBy(s => s.Name).ToDictionary(g => g.Key, g => (g.First().VertexCount, MaterialName(model, g.First().MaterialIndex))),
        model.Materials.GroupBy(m => m.Name).ToDictionary(g => g.Key, g => Signature(g.First())),
        string.Join('|', model.Skeleton.Select(b => $"{b.Name}:{b.Parent}:{b.Position}:{b.RotationDegrees}:{b.Scale}")));

    private static string MaterialName(ModelData model, int index) => (uint)index < (uint)model.Materials.Count ? model.Materials[index].Name : "";

    private static string Signature(MaterialData m) =>
        $"{m.ShaderArchive}|{m.ShadingModel}|{string.Join(',', m.Options.Select(o => o.Key + "=" + o.Value))}|{string.Join(',', m.Textures.Select(t => t.Sampler + "=" + t.Texture))}|{m.ParameterCount}|{m.RenderInfoCount}|{m.Source}|{Values(m.RenderInfos)}";

    private static string Values(IReadOnlyList<MaterialSetting>? settings) =>
        string.Join(',', (settings ?? []).Select(s => $"{s.Name}={string.Join(' ', s.Numbers)}{string.Join(' ', s.Words)}"));

    // True when everything in the other coverage is in this one.
    public bool Covers(ModelCoverage now) =>
        now.Skeleton == Skeleton
        && now.Materials.All(m => Materials.TryGetValue(m.Key, out string? sig) && sig == m.Value)
        && now.Shapes.All(s => Shapes.TryGetValue(s.Key, out var have) && have == s.Value);
}
