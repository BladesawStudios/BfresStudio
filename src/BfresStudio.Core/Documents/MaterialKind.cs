namespace BfresStudio;

/// <summary>One kind of material the game has: a shader, a shading model and the options and samplers that set it apart, with a material that is one to copy.</summary>
/// <remarks>Two materials that differ only in their colours and textures are one kind. The example is the lowest named of the materials of the kind, so the choice is the same every time.</remarks>
public sealed record MaterialKind(
    string Id,
    string Archive,
    string ShadingModel,
    IReadOnlyDictionary<string, string> Options,
    IReadOnlyList<string> Samplers,
    int Uses,
    string ExampleFile,
    string ExampleMaterial,
    string ExampleName)
{
    /// <summary>A line to find the kind by: its shading model and the options it sets.</summary>
    public string Summary => Options.Count == 0 ? ShadingModel : $"{ShadingModel}  ({string.Join(", ", Options.Select(o => $"{o.Key}={o.Value}").Take(4))}{(Options.Count > 4 ? ", ..." : "")})";
}

/// <summary>Every kind of material found in a game's model files.</summary>
public sealed record MaterialCatalogue(IReadOnlyList<MaterialKind> Kinds)
{
    public static MaterialCatalogue Empty { get; } = new([]);
}

/// <summary>Points a texture slot of a material at the texture of that name.</summary>
public sealed record SetMaterialTexture(int Model, int Material, int Slot, string Texture) : ModelEdit("Set Texture");

/// <summary>Adds a copy of a material of the game to a model: its shader, options, parameters, render state and texture names, under a new name.</summary>
public sealed record AddMaterial(int Model, MaterialKind Kind, string Name) : ModelEdit("Add Material");
