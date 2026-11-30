namespace BfresStudio.Shaded.King;

/// <summary>What a model a renderer has open was prepared from: what of the document it covers, and the materials as they were then.</summary>
/// <remarks>The materials are those of the first model, kept so that a parameter changed since can be told from one the prepared model already holds.</remarks>
internal sealed record PreparedState(PreparedCoverage Coverage, IReadOnlyList<MaterialData> Materials)
{
    public static PreparedState Of(ModelDocument document) => new(PreparedCoverage.Of(document), document.Models.Count > 0 ? document.Models[0].Materials : []);

    // The names of the shapes the model was prepared with.
    public string[] Shapes => [.. Coverage.Shapes.Keys];

    public bool Covers(ModelDocument document) => Coverage.Covers(PreparedCoverage.Of(document));

    public bool Has(string material) => Coverage.Materials.ContainsKey(material);
}
