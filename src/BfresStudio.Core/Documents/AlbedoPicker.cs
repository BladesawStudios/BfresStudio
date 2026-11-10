namespace BfresStudio;

/// <summary>Guesses which of a material's textures is its base colour, for the approximate textured view.</summary>
/// <remarks>
/// The games' shaders name the sampler slots, so the first choice is the sampler called <c>_a0</c> (albedo 0). Failing that, a texture whose name says albedo, colour or diffuse, then the first texture
/// that does not look like a normal, specular, emission, occlusion or mask map. A texture called <c>dummy</c> is a placeholder and never chosen. It is a guess: the real choice is made by the game's shader.
/// </remarks>
public static class AlbedoPicker
{
    private static readonly string[] ColourWords = ["alb", "col", "diff", "base"];
    private static readonly string[] OtherWords = ["nrm", "nor", "norm", "spm", "spec", "emi", "mtl", "rgh", "_ao", "occ", "mask", "msk", "_n0", "_s0", "lut"];

    public static string? Pick(MaterialData material)
    {
        var candidates = material.Textures.Where(t => !t.Texture.Equals("dummy", StringComparison.OrdinalIgnoreCase)).ToList();
        if (candidates.FirstOrDefault(t => t.Sampler == "_a0") is { } named) return named.Texture;
        if (candidates.FirstOrDefault(t => Has(t.Texture, ColourWords)) is { } coloured) return coloured.Texture;
        return candidates.FirstOrDefault(t => !Has(t.Texture, OtherWords))?.Texture;
    }

    private static bool Has(string name, string[] words) => words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));
}
