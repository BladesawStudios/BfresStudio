namespace BfresStudio;

/// <summary>Where a Breath of the Wild or Tears of the Kingdom face is cut open for the eyes behind it.</summary>
/// <remarks>
/// Such a face takes its transparency from the lash texture's alpha on its third coordinates, plus the brow texture's alpha less the brow's green on its fourth, plus one. The material's alpha test drops
/// what falls short.
/// </remarks>
public sealed record FaceOpenings(SurfaceMap Lash, SurfaceMap Brow)
{
    private sealed record Spelling(string Model, string Matrix, string Prefix, (string Option, string Value)[] Sum);

    private static readonly Spelling[] Spellings =
    [
        // The first calculated colour summing source 4's alpha, source 3's and one less source 4's green, with the transparency taken from it.
        new("uking_mat", "tex_srt", "uking_",
        [
            ("transparency_color", "200"), ("transparency_channel", "40"), ("color0_calc_type", "17"),
            ("color0_A", "4"), ("color0_A_channel", "40"), ("color0_B", "3"), ("color0_B_channel", "40"), ("color0_C", "4"), ("color0_C_channel", "21"),
        ]),
        // Tears of the Kingdom's faces leave that colour's options unset, and their shader sums the same.
        new("material", "p_tex_srt", "o_", [("transparency_color", "200"), ("transparency_channel", "40"), ("color0_calc_type", ""), ("texcoord4_mapping", "22"), ("texcoord5_mapping", "21")]),
    ];

    public static FaceOpenings? Of(MaterialData material)
    {
        if (material.AlphaClip is null) return null;
        if (Spellings.FirstOrDefault(s => s.Model == material.ShadingModel && s.Sum.All(o => material.Option(s.Prefix + o.Option, "") == o.Value)) is not { } spelt) return null;
        if (material.TextureOf(material.SamplerFor("_e0")) is not { } lash || material.TextureOf(material.SamplerFor("_t0")) is not { } brow) return null;
        return new FaceOpenings(Laid(material, spelt, lash, uv: 2, coordinates: 5), Laid(material, spelt, brow, uv: 3, coordinates: 4));
    }

    private static SurfaceMap Laid(MaterialData material, Spelling spelt, string texture, int uv, int coordinates)
    {
        SurfaceMap map = new(texture, Uv: uv);
        string number = material.Option($"{spelt.Prefix}texcoord{coordinates}_srt", "-1");
        return material.Matrix(spelt.Matrix + number) is { } matrix ? map with { Transform = matrix } : map;
    }
}
