namespace BfresStudio;

/// <summary>A type of texture a material can take, such as a normal map or roughness, and the sampler names that hold it.</summary>
/// <remarks>
/// Shader slot names don't say what textures are (TotK's <c>_s0</c> gets a normal map), but material sampler names do. A type lists the stems (<see cref="SamplerHints.Stem"/>) holding it, so packed
/// textures count for each part (<c>_rah0</c> is roughness, occlusion and height). Layers are distinct layer numbers, and <see cref="All"/> is in display order.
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
