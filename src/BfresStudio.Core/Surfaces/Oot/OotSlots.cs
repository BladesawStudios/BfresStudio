using System.Numerics;

namespace BfresStudio;

/// <summary>The eight texture slots of an Ocarina of Time material: which texture fills each and how it is laid on the shape.</summary>
/// <remarks>
/// A slot reads the shader sampler its <c>ns_textureN_sampler</c> option names, its own where that is unset or names none of the eight, and the material's sampler assignments say which of its samplers fills it.
/// <c>ns_textureN_texcoord</c> picks one of the shader's texture coordinates, which takes the shape's second set where its <c>ns_texcoordK_mapping</c> is 1, and the texture matrix its <c>ns_texcoordK_srt</c> names.
/// A texture's kind is the last part of its name, such as <c>Alb</c> or <c>RAH</c>.
/// </remarks>
internal sealed class OotSlots(MaterialData material)
{
    private static readonly string[] Samplers = ["_a0", "_n0", "_r0", "_m0", "_ao0", "_s0", "_a1", "_n1"];

    public SurfaceMap? this[int slot]
    {
        get
        {
            int from = int.TryParse(material.Option($"ns_texture{slot}_sampler", ""), out int named) && named >= 0 && named < Samplers.Length ? named : slot;
            if (material.TextureOf(material.SamplerFor(Samplers[from])) is not { } texture) return null;
            string coordinates = material.Option($"ns_texture{slot}_texcoord", "0");
            int uv = material.Option($"ns_texcoord{coordinates}_mapping", "0") == "1" ? 1 : 0;
            SurfaceMap map = new(texture, Uv: uv);
            return material.Matrix($"ns_tex_mtx{material.Option($"ns_texcoord{coordinates}_srt", "-1")}") is { } matrix ? map with { Transform = matrix } : map;
        }
    }

    // The slot a select code names, for the codes 0 to 7 that name one.
    public SurfaceMap? Selected(string code) => code.Length == 1 && code[0] is >= '0' and <= '7' ? this[code[0] - '0'] : null;

    // A texture picked by its name, laid on as the first slot that reads it is.
    public SurfaceMap Holding(string texture) =>
        Enumerable.Range(0, Samplers.Length).Select(i => this[i]).FirstOrDefault(m => m?.Texture == texture) ?? new SurfaceMap(texture);

    // The textures of any of these kinds, in slot order, each once.
    public IEnumerable<SurfaceMap> OfKind(params string[] kinds) =>
        Enumerable.Range(0, Samplers.Length).Select(i => this[i]).OfType<SurfaceMap>().Where(m => Is(m, kinds)).DistinctBy(m => m.Texture);

    public static bool Is(SurfaceMap? map, params string[] kinds) =>
        map is not null && kinds.Contains(map.Texture[(map.Texture.LastIndexOf('_') + 1)..].Split('.')[0], StringComparer.OrdinalIgnoreCase);
}
