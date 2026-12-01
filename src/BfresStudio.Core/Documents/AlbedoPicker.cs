namespace BfresStudio;

/// <summary>Guesses which of a material's textures is its base colour, for the approximate textured view.</summary>
/// <remarks>
/// The games' shaders name the sampler slots, so the first choice is the sampler called <c>_a0</c> (albedo 0), or in BotW a colour texture the material assigns to it instead. Failing that, a texture named
/// as albedo, colour or diffuse, then the first that does not look like another kind of map. A texture called <c>dummy</c> is never chosen, and the real choice is the game shader's.
/// </remarks>
public static class AlbedoPicker
{
    private static readonly string[] ColourWords = ["alb", "col", "diff", "base"];
    private static readonly string[] OtherWords = ["nrm", "nor", "norm", "spm", "spec", "emi", "mtl", "rgh", "_ao", "occ", "mask", "msk", "_n0", "_s0", "lut"];

    public static string? Pick(MaterialData material)
    {
        var candidates = material.Textures.Where(t => !t.Texture.Equals("dummy", StringComparison.OrdinalIgnoreCase)).ToList();
        // A BotW face gives its shader's first colour another sampler than the one of that name, which holds the lashes.
        if (material.ShadingModel == "uking_mat" && candidates.FirstOrDefault(t => t.Sampler == material.SamplerFor("_a0")) is { } given && Has(given.Texture, ColourWords) && !Has(given.Texture, OtherWords)) return given.Texture;
        if (candidates.FirstOrDefault(t => t.Sampler == "_a0") is { } named) return named.Texture;
        if (candidates.FirstOrDefault(t => Has(t.Texture, ColourWords)) is { } coloured) return coloured.Texture;
        return candidates.FirstOrDefault(t => !Has(t.Texture, OtherWords))?.Texture;
    }

    private static bool Has(string name, string[] words) => words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));
}
