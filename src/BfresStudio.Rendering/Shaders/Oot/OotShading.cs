using System.Numerics;

namespace BfresStudio.Rendering;

/// <summary>Gives <c>Oot.frag</c> the textures and values of an Ocarina of Time surface.</summary>
/// <remarks>A part with no texture on the card takes the surface's own value for it, or a plain one.</remarks>
internal static class OotShading
{
    public static ShadingBinding Bind(Surface surface, TextureSet textures)
    {
        ShadingTexture Read(string part, SurfaceMap? map) => ShadingTexture.Of(part, map, textures);
        ShadingTexture albedo = Read("albedo", surface.Albedo), overlay = Read("overlay", surface.Overlay?.Map), cover = Read("cover", surface.Overlay?.Mask);
        ShadingTexture normal = Read("normal", surface.Normal), detail = Read("detail", surface.DetailNormal);
        ShadingTexture roughness = Read("roughness", surface.Roughness), metal = Read("metal", surface.Metal);
        ShadingTexture occlusion = Read("occlusion", surface.Occlusion), crevice = Read("crevice", surface.DetailOcclusion);
        ShadingTexture opacity = Read("opacity", surface.Opacity), glow = Read("glow", surface.Glow?.Map);
        return new ShadingBinding([albedo, overlay, cover, normal, detail, roughness, metal, occlusion, crevice, opacity, glow], program =>
        {
            program.Set("hasAlbedo", albedo.Texture != 0 ? 1f : 0f);
            // Below zero says there is no colour, and the shader then shows clay.
            program.Set("plainColour", surface.Colour ?? -Vector3.One);
            program.Set("coverChannel", overlay.Texture != 0 ? cover.Mask : Vector4.Zero);
            program.Set("hasNormal", normal.Texture != 0 ? 1f : 0f);
            program.Set("hasDetail", detail.Texture != 0 ? 1f : 0f);
            Value(program, roughness, surface.RoughnessValue ?? 0.6f);
            Value(program, metal, surface.MetalValue ?? 0f);
            Value(program, occlusion, 1f);
            Value(program, crevice, 1f);
            Value(program, opacity, surface.OpacityValue ?? 1f);
            program.Set("glowTint", glow.Texture != 0 ? surface.Glow!.Tint : Vector3.Zero);
            program.Set("scatter", surface.Scatter ?? Vector3.Zero);
            program.Set("sheenPower", surface.Sheen?.Power ?? 1f);
            program.Set("sheenScale", surface.Sheen?.Scale ?? 1f);
            program.Set("seeThrough", surface.Blend != MaterialBlend.Opaque ? 1 : 0);
            program.Set("additive", surface.Blend == MaterialBlend.Additive ? 1 : 0);
        }, surface.Blend);
    }

    // A single value is the texture's masked channel plus a base: the mask is empty without a texture, and the base zero with one.
    private static void Value(ShaderProgram program, ShadingTexture texture, float plain)
    {
        program.Set($"{texture.Part}Channel", texture.Mask);
        program.Set($"{texture.Part}Base", texture.Texture != 0 ? 0f : plain);
    }
}
