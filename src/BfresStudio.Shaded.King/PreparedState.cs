namespace BfresStudio.Shaded.King;

/// <summary>What a file a renderer has open was prepared from: what of the document it covers, and each model's materials as they were then.</summary>
/// <remarks>The materials are kept by the model's name, so that a parameter changed since can be told from one the prepared model already holds.</remarks>
internal sealed record PreparedState(PreparedCoverage Coverage, IReadOnlyDictionary<string, IReadOnlyList<MaterialData>> Materials)
{
    public static PreparedState Of(ModelDocument document) =>
        new(PreparedCoverage.Of(document), document.Models.GroupBy(m => m.Name).ToDictionary(g => g.Key, g => g.First().Materials));

    // The names of the shapes the first model was prepared with.
    public string[] Shapes => Coverage.Models.Count > 0 ? [.. Coverage.Models[0].Shapes.Keys] : [];

    public bool Covers(ModelDocument document) => Coverage.Covers(PreparedCoverage.Of(document));

    public bool Has(string model, string material) => Coverage.Model(model)?.Materials.ContainsKey(material) == true;

    // The words that turn the prepared parameters of a model's materials into those it holds now.
    public List<NamedWrite> Changes(ModelData now) => Materials.TryGetValue(now.Name, out var prepared) ? ParameterChanges.Between(prepared, now.Materials) : [];
}
