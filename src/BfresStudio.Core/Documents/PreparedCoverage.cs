namespace BfresStudio;

/// <summary>What a model prepared for the game's renderer holds, by name, so an edit can be told apart from one that needs the model prepared again.</summary>
/// <remarks>
/// An edit the preparation already covers (deleting or hiding things, bringing them back) only changes what is drawn; one it does not (a new object, material, texture or skeleton, a rename) has the
/// model prepared again from the file as it is now. Shapes and materials are found by name, and a material counts as the same while its shader, options, textures, number of parameters, render info and
/// source are. The values of its parameters are not part of that: a renderer writes them into the model it has (<see cref="ParameterChanges"/>).
/// </remarks>
public sealed record PreparedCoverage(Dictionary<string, (int Vertices, string Material)> Shapes, Dictionary<string, string> Materials, string Skeleton, HashSet<string> Textures)
{
    public static PreparedCoverage Of(ModelDocument document)
    {
        ModelData model = document.Models.Count > 0 ? document.Models[0] : new ModelData("", [], []);
        return new PreparedCoverage(
            model.Shapes.GroupBy(s => s.Name).ToDictionary(g => g.Key, g => (g.First().VertexCount, MaterialName(model, g.First().MaterialIndex))),
            model.Materials.GroupBy(m => m.Name).ToDictionary(g => g.Key, g => Signature(g.First())),
            string.Join('|', model.Skeleton.Select(b => $"{b.Name}:{b.Parent}:{b.Position}:{b.RotationDegrees}:{b.Scale}")),
            [.. document.Textures.Select(t => $"{t.Name}:{t.Width}x{t.Height}:{t.Format}")]);
    }

    private static string MaterialName(ModelData model, int index) => (uint)index < (uint)model.Materials.Count ? model.Materials[index].Name : "";

    private static string Signature(MaterialData m) =>
        $"{m.ShaderArchive}|{m.ShadingModel}|{string.Join(',', m.Options.Select(o => o.Key + "=" + o.Value))}|{string.Join(',', m.Textures.Select(t => t.Sampler + "=" + t.Texture))}|{m.ParameterCount}|{m.RenderInfoCount}|{m.Source}|{Values(m.RenderInfos)}";

    private static string Values(IReadOnlyList<MaterialSetting>? settings) =>
        string.Join(',', (settings ?? []).Select(s => $"{s.Name}={string.Join(' ', s.Numbers)}{string.Join(' ', s.Words)}"));

    // True when everything in the other coverage is in this one.
    public bool Covers(PreparedCoverage now) =>
        now.Skeleton == Skeleton && now.Textures.IsSubsetOf(Textures)
        && now.Materials.All(m => Materials.TryGetValue(m.Key, out string? sig) && sig == m.Value)
        && now.Shapes.All(s => Shapes.TryGetValue(s.Key, out var have) && have == s.Value);
}
