namespace BfresStudio.Shaded.King;

/// <summary>What a material's thumbnail is drawn from, so that it is drawn again only when one of these differs.</summary>
/// <remarks>The open model, the material as the document has it, and how many shapes of the first model use it.</remarks>
internal readonly record struct MaterialStamp(PreparedState? Model, MaterialData Material, int Shapes)
{
    public static MaterialStamp Of(PreparedState? model, ModelData data, int material) =>
        new(model, data.Materials[material], data.Shapes.Count(s => s.MaterialIndex == material && s.Indices.Length > 0));
}
