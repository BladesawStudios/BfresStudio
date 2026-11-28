namespace BfresStudio;

/// <summary>A type of texture a material can take, such as a normal map or roughness, and the sampler names that hold it.</summary>
/// <remarks>
/// A material's own sampler names say what its textures are (<c>_n0</c> is a normal map), which the shader's slot names do not: Tears of the Kingdom feeds its slot <c>_s0</c> a normal map. A type lists the
/// stems (<see cref="SamplerHints.Stem"/>) of every sampler that holds it, so a packed texture counts for each thing packed in it: <c>_rah0</c> is roughness, ambient occlusion and height. A material has as many
/// layers of a type as there are different layer numbers among those samplers, so <c>_rgh0</c> and <c>rgh0</c> are one layer of roughness. <see cref="All"/> is in the order the types are listed to the user.
/// </remarks>
public sealed record SamplerType(string Name, IReadOnlyList<string> Stems)
{
    public static IReadOnlyList<SamplerType> All { get; } =
    [
        new("Albedo", ["a"]),
        new("Normal", ["n"]),
        new("Roughness", ["rgh", "rah", "rmh"]),
        new("Metalness", ["mt", "rmh"]),
        new("Ambient occlusion", ["ao", "rah"]),
        new("Height", ["hgt", "rah", "rmh"]),
        new("Specular", ["s"]),
        new("Emission", ["e", "ec", "em", "emission"]),
        new("Packed RAH", ["rah"]),
        new("Packed RMH", ["rmh"]),
        new("Second albedo", ["sd"]),
        new("Mask", ["ms"]),
        new("Colour mask", ["cm"]),
        new("Transmission", ["trs", "trc", "z"]),
        new("Thickness", ["th"]),
        new("Effect", ["fx"]),
        new("Indirect", ["i", "ind"]),
        new("Tangent", ["tgt"]),
        new("General", ["gn"]),
    ];

    public int LayersIn(IEnumerable<string> samplers) => samplers.Where(s => Stems.Contains(SamplerHints.Stem(s))).Select(SamplerHints.LayerOf).Distinct().Count();
}
