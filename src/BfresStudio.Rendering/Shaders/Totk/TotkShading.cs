using System.Numerics;

namespace BfresStudio.Rendering;

/// <summary>Gives <c>Totk.frag</c> the textures and values of a Tears of the Kingdom surface.</summary>
/// <remarks>A shine, metal or opacity with no texture on the card takes a plain value.</remarks>
internal static class TotkShading
{
    // The mask of an absent scalar is zero, and this is the shine of a material with no mask for it.
    private const float PlainSpecular = 0.2f;

    public static ShadingBinding Bind(Surface surface, TextureSet textures)
    {
        ShadingTexture Read(string part, SurfaceMap? map) => ShadingTexture.Of(part, map, textures);
        ShadingTexture albedo = Read("albedo", surface.Albedo), normal = Read("normal", surface.Normal), specular = Read("specular", surface.Specular);
        ShadingTexture metal = Read("metal", surface.Metal), opacity = Read("opacity", surface.Opacity), glow = Read("glow", surface.Glow?.Map);
        Vector3 tint = glow.Texture != 0 ? surface.Glow!.Tint : Vector3.Zero;
        return new ShadingBinding([albedo, normal, specular, metal, opacity, glow], program =>
        {
            program.Set("hasAlbedo", albedo.Texture != 0 ? 1f : 0f);
            program.Set("hasNormal", normal.Texture != 0 ? 1f : 0f);
            program.Set("specularMask", specular.Mask);
            program.Set("specularBase", specular.Texture != 0 ? 0f : PlainSpecular);
            program.Set("metalMask", metal.Mask);
            program.Set("opacityMask", opacity.Mask);
            program.Set("opacityBase", opacity.Texture != 0 ? 0f : 1f);
            program.Set("glowTint", tint);
        });
    }
}
