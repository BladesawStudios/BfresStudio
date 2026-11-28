namespace BfresStudio;

/// <summary>One kind of material the game has: a shader, a shading model and the options, shader samplers and vertex attributes that set it apart.</summary>
/// <remarks>Two materials that differ only in their colours and textures are one kind. The textures a material takes are its own and are listed per material (<see cref="MaterialCatalogue.SamplersOf"/>).</remarks>
public sealed record MaterialKind(
    string Id,
    string Archive,
    string ShadingModel,
    IReadOnlyDictionary<string, string> Options,
    IReadOnlyList<string> Attributes,
    int Uses,
    IReadOnlyDictionary<int, int> SkinCounts)
{
    /// <summary>A line to find the kind by: its shading model and the options it sets.</summary>
    public string Summary => Options.Count == 0 ? ShadingModel : $"{ShadingModel}  ({string.Join(", ", Options.Select(o => $"{o.Key}={o.Value}").Take(4))}{(Options.Count > 4 ? ", ..." : "")})";
}

/// <summary>One material of one of the game's models: which kind it is, the model file it is in (an index into <see cref="MaterialCatalogue.Files"/>), the key it has there, its name and the samplers it has (an index into <see cref="MaterialCatalogue.SamplerSets"/>).</summary>
public sealed record MaterialEntry(int Kind, int File, string Key, string Name, int Samplers);

/// <summary>Every material of every model of a game, grouped into kinds.</summary>
/// <remarks>Each material is listed, not only one example per kind, so one can be found by the model it belongs to and a whole family of materials seen together. Many materials have the same sampler names, so each list of them is held once.</remarks>
public sealed record MaterialCatalogue(IReadOnlyList<MaterialKind> Kinds, IReadOnlyList<string> Files, IReadOnlyList<MaterialEntry> Entries, IReadOnlyList<IReadOnlyList<string>> SamplerSets)
{
    public static MaterialCatalogue Empty { get; } = new([], [], [], []);

    /// <summary>The names of a material's samplers, one for each texture it takes.</summary>
    public IReadOnlyList<string> SamplersOf(MaterialEntry entry) => SamplerSets[entry.Samplers];

    /// <summary>The model file (a path in the romfs) an entry was found in.</summary>
    public string FileOf(MaterialEntry entry) => Files[entry.File];

    /// <summary>The model's name as the game's files call it: the file name without its folders and compression suffix.</summary>
    public string ModelOf(MaterialEntry entry)
    {
        string name = Path.GetFileName(Files[entry.File]);
        foreach (string suffix in new[] { ".zs", ".mc" })
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) name = name[..^suffix.Length];
        if (name.EndsWith(".sbfres", StringComparison.OrdinalIgnoreCase)) return name[..^7];
        return name.EndsWith(".bfres", StringComparison.OrdinalIgnoreCase) ? name[..^6] : name;
    }
}

/// <summary>Points a texture slot of a material at the texture of that name.</summary>
public sealed record SetMaterialTexture(int Model, int Material, int Slot, string Texture) : ModelEdit("Set Texture");

/// <summary>Draws an object with another material of the same model.</summary>
/// <remarks>SkinCount, when it is not -1, is the skin count the object is raised to for the material (<see cref="SkinFit"/>); Attributes are the vertex attributes the material reads, and those the object lacks and the studio can make (<see cref="VertexAttributes"/>) are added to it.</remarks>
public sealed record SetShapeMaterial(int Model, int Shape, int Material, int SkinCount = -1, IReadOnlyList<string>? Attributes = null) : ModelEdit("Set Object Material");

/// <summary>Adds a copy of a material of the game to a model: its shader, options, parameters, render state and texture names, under a new name.</summary>
public sealed record AddMaterial(int Model, string File, string Key, string Name) : ModelEdit("Add Material");

/// <summary>Puts a copy of a material of the game in the place of a model's material, under the name that one had.</summary>
/// <remarks>The textures of the replaced material are bound to the samplers of the copy that take them (<see cref="TexturePort"/>). Every object that uses the material is given the vertex data in <see cref="Attributes"/> that it lacks, and raised to one of <see cref="SkinCounts"/> when its vertex layout allows (<see cref="SkinFit"/>).</remarks>
public sealed record ReplaceMaterialWith(int Model, int Material, string File, string Key, IReadOnlyList<string>? Attributes = null, IReadOnlyList<int>? SkinCounts = null) : ModelEdit("Replace Material");
