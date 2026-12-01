using System.Numerics;

namespace BfresStudio.Rendering;

/// <summary>Gives <c>Totk.frag</c> the textures and values of a Tears of the Kingdom surface.</summary>
/// <remarks>
/// Missing shine, metal or opacity textures take plain values; eyes use spots instead of shine. Colour is sRGB, or linear from one and two channel textures. The sun is fixed 0.6 radians up toward +X,
/// like the game's preview.
/// </remarks>
internal static class TotkShading
{
    private const float PlainSpecular = 0.2f;
    private const int Dyes = 3;
    private static readonly Vector3 ToSun = new(MathF.Cos(0.6f), MathF.Sin(0.6f), 0);
    private static readonly Vector2 NoSpot = new(0, 2);
    // A person's two spots show 0.2 in shade and 0.5 in sun; an animal's one shows fully.
    private static readonly Vector2 PairShown = new(0.2f, 0.5f), LoneShown = Vector2.One;

    public static ShadingBinding Bind(Surface surface, TextureSet textures)
    {
        ShadingTexture Read(string part, SurfaceMap? map) => ShadingTexture.Of(part, map, textures);
        ShadingTexture albedo = Read("albedo", surface.Albedo), normal = Read("normal", surface.Normal), specular = Read("specular", surface.Specular);
        ShadingTexture metal = Read("metal", surface.Metal), opacity = Read("opacity", surface.Opacity), glow = Read("glow", surface.Glow?.Map);
        ShadingTexture glowMask = Read("glowMask", surface.Glow?.Mask), occlusion = Read("occlusion", surface.Occlusion);
        ShadingTexture[] dyes = [.. Enumerable.Range(0, Dyes).Select(i => Read($"dye{i}", surface.Dyes.ElementAtOrDefault(i)?.Mask))];
        Vector3 tint = glow.Texture != 0 ? surface.Glow!.Tint : Vector3.Zero;
        TextureImage? colour = surface.Albedo is { } map ? textures.Image(map.Texture) : null;
        TextureImage? light = surface.Glow is { } gives ? textures.Image(gives.Map.Texture) : null;
        return new ShadingBinding([albedo, normal, specular, metal, opacity, glow, glowMask, occlusion, .. dyes], program =>
        {
            program.Set("hasAlbedo", albedo.Texture != 0 ? 1f : 0f);
            program.Set("albedoCurved", colour is { Linear: true } ? 0f : 1f);
            program.Set("albedoBlue", Blue(colour));
            program.Set("glowBlue", Blue(light));
            // Below zero shows clay.
            program.Set("plainColour", surface.Colour ?? -Vector3.One);
            for (int i = 0; i < Dyes; i++) Dye(program, dyes[i], surface.Dyes.ElementAtOrDefault(i));
            program.Set("hasNormal", normal.Texture != 0 ? 1f : 0f);
            // Eyes glint through their spots only.
            program.Set("specularMask", surface.Glint is null ? specular.Mask : Vector4.Zero);
            program.Set("specularBase", specular.Texture != 0 || surface.Glint is not null ? 0f : PlainSpecular);
            program.Set("metalMask", metal.Mask);
            program.Set("metalBase", surface.AllMetal ? 1f : 0f);
            program.Set("opacityMask", opacity.Mask);
            program.Set("opacityBase", opacity.Texture != 0 ? 0f : 1f);
            program.Set("occlusionMask", occlusion.Mask);
            program.Set("occlusionBase", occlusion.Texture != 0 ? 0f : 1f);
            program.Set("shineSpread", surface.Skin ? 20f : 12f);
            program.Set("shineFall", surface.Skin ? 1f : 0.4f);
            program.Set("hair", surface.Hair ? 1f : 0f);
            program.Set("eyeball", surface.Eyeball ? 1f : 0f);
            program.Set("shineReach", surface.ShineReach);
            Grain(program, surface.Grain);
            Glint(program, surface.Glint);
            program.Set("glowTint", tint);
            program.Set("glowMaskChannel", glowMask.Mask);
            program.Set("glowMaskBase", surface.Glow?.Mask is null ? 1f : 0f);
        }, surface.Blend) { Sun = ToSun };
    }

    // Restores the file's blue where it was rebuilt for display.
    private static Vector3 Blue(TextureImage? image) => image?.RebuiltBlue is { } own ? new Vector3(0, own, 0) : Vector3.UnitX;

    // The axis crosses the stripes; its length is stripes per unit.
    private static void Grain(ShaderProgram program, SurfaceGrain? grain)
    {
        var (sin, cos) = MathF.SinCos(grain?.Turn ?? 0);
        float count = grain?.Count ?? 0;
        program.Set("grainAxis", new Vector3(cos * count, sin * count, grain?.Start ?? 0));
        program.Set("grainUv", (float)(grain?.Uv ?? 0));
        program.Set("grainAmount", grain is null ? 0f : 1f);
    }

    private static void Glint(ShaderProgram program, SurfaceGlint? glint)
    {
        program.Set("glintStrength", glint?.Strength ?? 0);
        program.Set("glintShown", glint?.Second is null ? LoneShown : PairShown);
        var (sin, cos) = MathF.SinCos(glint?.Turn ?? 0);
        Vector2 spread = glint?.Spread ?? Vector2.Zero;
        program.Set("glintAcross", new Vector2(cos, sin) * spread.X);
        program.Set("glintDown", new Vector2(-sin, cos) * spread.Y);
        program.Set("glintFirst", Spot(glint?.First));
        program.Set("glintSecond", Spot(glint?.Second));
    }

    private static Vector2 Spot(SurfaceSpot? spot) => spot is null ? NoSpot : new Vector2(spot.Scale, spot.Offset);

    // An unmasked dye covers everything; a mask not uploaded covers nothing.
    private static void Dye(ShaderProgram program, ShadingTexture mask, SurfaceDye? dye)
    {
        program.Set($"{mask.Part}Colour", dye?.Colour ?? Vector3.One);
        program.Set($"{mask.Part}Channel", mask.Mask);
        program.Set($"{mask.Part}Base", dye is { Mask: null } ? 1f : 0f);
    }
}
