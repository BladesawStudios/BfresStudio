namespace BfresStudio;

/// <summary>What becomes of a material's textures when another material takes its place: which each sampler of the new one is bound to, and which are left without a sampler.</summary>
/// <remarks>
/// A sampler takes the texture of the old same-named sampler, else same stem and layer, never across stems, since packed channels differ. <see cref="Textures"/> follows the new samplers, null where
/// one keeps its own; <see cref="Dropped"/> holds textures nothing takes.
/// </remarks>
public sealed record TexturePort(IReadOnlyList<string?> Textures, IReadOnlyList<MaterialTexture> Dropped)
{
    public static TexturePort Plan(IReadOnlyList<MaterialTexture> old, IReadOnlyList<string> samplers)
    {
        MaterialTexture[] bound = [.. old.Where(t => t.Texture.Length > 0)];
        string?[] taken =
        [
            .. samplers.Select(sampler => (bound.FirstOrDefault(t => t.Sampler == sampler)
                ?? bound.FirstOrDefault(t => SamplerHints.Stem(t.Sampler) == SamplerHints.Stem(sampler) && SamplerHints.LayerOf(t.Sampler) == SamplerHints.LayerOf(sampler)))?.Texture),
        ];
        return new TexturePort(taken, [.. bound.Where(t => !taken.Contains(t.Texture))]);
    }
}
