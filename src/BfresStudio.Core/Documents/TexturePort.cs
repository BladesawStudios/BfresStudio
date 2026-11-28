namespace BfresStudio;

/// <summary>What becomes of a material's textures when another material takes its place: which each sampler of the new one is bound to, and which are left without a sampler.</summary>
/// <remarks>
/// A sampler takes the texture of the old sampler of the same name, or else of one with the same stem and layer (<c>rgh0</c> and <c>_rgh0</c>). Textures are never moved between different stems: a packed
/// texture keeps other things in its channels than a plain one. <see cref="Textures"/> follows the new samplers, with null where one keeps the texture it came with, either because the old material had no
/// such sampler or because it was empty. <see cref="Dropped"/> holds the old bindings whose texture no sampler takes.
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
