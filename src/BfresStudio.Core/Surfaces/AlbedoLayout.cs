namespace BfresStudio;

/// <summary>A material's picked colour texture and how it is laid on the shape, for a view that draws a material by that alone.</summary>
/// <remarks>
/// The texture is the one <see cref="AlbedoPicker"/> picks, on the shape's first coordinates. A Breath of the Wild material names in its options which coordinates and which texture matrix its first texture
/// takes, and an albedo that fills that texture takes them too.
/// </remarks>
public static class AlbedoLayout
{
    public static SurfaceMap? Of(MaterialData material)
    {
        if (AlbedoPicker.Pick(material) is not { } texture) return null;
        SurfaceMap map = new(texture);
        string coordinates = material.Option("uking_texture0_texcoord", "");
        if (coordinates.Length == 0 || material.TextureOf(material.SamplerFor("_a0")) != texture) return map;
        map = map with { Uv = material.Option($"uking_texcoord{coordinates}_mapping", "0") == "1" ? 1 : 0 };
        return material.Matrix($"tex_srt{material.Option($"uking_texcoord{coordinates}_srt", "-1")}") is { } matrix ? map with { Transform = matrix } : map;
    }
}
