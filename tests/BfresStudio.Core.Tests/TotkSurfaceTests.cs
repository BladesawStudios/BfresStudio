using System.Globalization;
using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class TotkSurfaceTests
{
    // The samplers and textures are given as "name=value" pairs.
    private static MaterialData Material(string textures, string assigns = "", string options = "")
    {
        static List<KeyValuePair<string, string>> Pairs(string text) =>
            [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=', 2)).Select(p => new KeyValuePair<string, string>(p[0], p[1]))];

        return new MaterialData("Mt", "material", "material", Pairs(options), [.. Pairs(textures).Select(p => new MaterialTexture(p.Key, p.Value))], 0, 0, SamplerAssigns: Pairs(assigns));
    }

    [Fact]
    public void ASpmGivesItsRedToTheShineAndItsGreenToTheMetal()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm _s0=A_Spm", "_a0=_a0 _s0=_s0 _n0=_n0",
            "o_metal_color=1 o_metal_channel=20 o_specmask_scaler=1 o_specular_channel=10"))!;
        Assert.Equal(new Surface(new SurfaceMap("A_Alb"), new SurfaceMap("A_Nrm"), new SurfaceMap("A_Spm", 0), new SurfaceMap("A_Spm", 1), new SurfaceMap("A_Alb", 3)), surface);
    }

    // The yellow normal maps: the second slot is filled by the material's normal sampler, and its blue is the shine mask.
    [Fact]
    public void ANormalMapInTheSecondSlotCanHoldTheShineInItsBlue()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm", "_a0=_a0 _s0=_n0",
            "o_normal_color=1 o_specmask_scaler=1 o_specular_channel=30 o_metal_color=0 o_metal_channel=10"))!;
        Assert.Equal(new SurfaceMap("A_Nrm"), surface.Normal);
        Assert.Equal(new SurfaceMap("A_Nrm", 2), surface.Specular);
        Assert.Null(surface.Metal);
    }

    [Fact]
    public void AMetalTextureFeedsTheMetalFromItsSlot()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _mt0=A_Mtl", "_s0=_mt0", "o_metal_color=1 o_metal_channel=10"))!;
        Assert.Equal(new SurfaceMap("A_Mtl", 0), surface.Metal);
    }

    // With no options the normal map is the third slot, and nothing is shiny or metal.
    [Fact]
    public void UnsetOptionsTakeTheShadersDefaults()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm"))!;
        Assert.Equal(("A_Alb", "A_Nrm"), (surface.Albedo!.Texture, surface.Normal!.Texture));
        Assert.Null(surface.Specular);
        Assert.Null(surface.Metal);
        // An option the file leaves at its default says the same.
        MaterialData written = Material("_a0=A_Alb _n0=A_Nrm") with { Options = [new("o_normal_color", "<Default Value>"), new("o_metal_color", "<Default Value>")] };
        Assert.Equal(surface, TotkSurface.Read(written));
    }

    [Theory]
    [InlineData("False")]
    [InlineData("0")]
    public void ANormalMapThatIsTurnedOffIsLeftOut(string value) =>
        Assert.Null(TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm", options: $"o_enable_normalmap={value}"))!.Normal);

    [Fact]
    public void AValueTheShaderComputesFallsBackToTheUsualSampler()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _a1=B_Alb _n0=A_Nrm _s0=A_Spm _mt0=A_Mtl", options: "o_albedo_color=203 o_normal_color=201 o_specmask_scaler=400 o_metal_color=200"))!;
        Assert.Equal(("A_Alb", "A_Nrm"), (surface.Albedo!.Texture, surface.Normal!.Texture));
        Assert.Equal(new SurfaceMap("A_Spm", 0), surface.Specular);
        Assert.Equal(new SurfaceMap("A_Mtl", 0), surface.Metal);
    }

    [Fact]
    public void AComputedMetalKeptInAGreenIsReadFromTheSpm() =>
        Assert.Equal(new SurfaceMap("A_Spm", 1), TotkSurface.Read(Material("_a0=A_Alb _s0=A_Spm", options: "o_metal_color=203 o_metal_channel=20"))!.Metal);

    // Link's hood: the colour lies on the first texture coordinates, the normal map and the _Spm on the second.
    [Fact]
    public void ASlotOnTheSecondTextureCoordinatesSaysSo()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm _s0=A_Spm", "_a0=_a0 _s0=_s0 _n0=_n0",
            "o_specmask_scaler=1 o_texture1_texcoord=1 o_texture2_texcoord=1"))!;
        Assert.Equal((0, 1, 1), (surface.Albedo!.Uv, surface.Normal!.Uv, surface.Specular!.Uv));
    }

    [Theory]
    [InlineData("402", null)]
    [InlineData("300", 3)]
    [InlineData("0", 3)]
    public void OpacityIsTheAlbedosAlphaUnlessTheMaterialIsOpaque(string code, int? channel)
    {
        SurfaceMap? opacity = TotkSurface.Read(Material("_a0=A_Alb", options: $"o_transparency_color={code}"))!.Opacity;
        Assert.Equal(channel is { } c ? new SurfaceMap("A_Alb", c) : null, opacity);
    }

    // Construct and Gleeok eyes: the value is computed, and what is glowing is the texture the material binds as _e0.
    [Theory]
    [InlineData("207", "0 1 0", "0 0 1", "0 1 0")]
    [InlineData("201", "1 1 1", "0 0 1", "0 0 1")]
    [InlineData("206", "0 1 0", "0 0 1", "0 0 1")]
    [InlineData("200", "4 2 0", "0 0 1", "1 0.5 0")]
    public void AComputedGlowTintsTheEmissionTexture(string code, string first, string second, string tint)
    {
        static Vector3 Rgb(string text) => text.Split(' ').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray() is [var r, var g, var b] ? new Vector3(r, g, b) : default;
        MaterialData material = Material("_a0=A_Alb _e0=A_Emm", "_n0=_e0", $"o_enable_emission=True o_emission_color={code}") with
        {
            Params = [new("p_const_color0", new Vector4(Rgb(first), 1)), new("p_const_color1", new Vector4(Rgb(second), 1))],
        };
        Assert.Equal(new SurfaceGlow(new SurfaceMap("A_Emm"), Rgb(tint)), TotkSurface.Read(material)!.Glow);
    }

    // A sword whose blade lights up while the game plays: the strength rests at zero.
    [Theory]
    [InlineData("201", 0f, false)]
    [InlineData("201", 4f, true)]
    [InlineData("207", 0f, true)]
    public void AGlowWhoseStrengthIsZeroIsDark(string code, float strength, bool glows)
    {
        MaterialData material = Material("_a0=A_Alb _e0=A_Emm", options: $"o_enable_emission=True o_emission_color={code}") with { Params = [new("p_const_value0", new Vector4(strength, 0, 0, 0))] };
        Assert.Equal(glows, TotkSurface.Read(material)!.Glow is not null);
    }

    [Fact]
    public void AGlowNamedByASlotIsThatTextureAsItIs() =>
        Assert.Equal(new SurfaceGlow(new SurfaceMap("A_Alb"), Vector3.One), TotkSurface.Read(Material("_a0=A_Alb _e0=A_Emm", options: "o_enable_emission=1"))!.Glow);

    [Theory]
    [InlineData("_a0=A_Alb _e0=A_Emm", "o_emission_color=202")]
    [InlineData("_a0=A_Alb", "o_enable_emission=True o_emission_color=202")]
    public void NothingGlowsWithoutEmissionTurnedOnAndATextureForIt(string textures, string options) =>
        Assert.Null(TotkSurface.Read(Material(textures, options: options))!.Glow);

    [Fact]
    public void APlaceholderTextureAndAnotherShaderAreNotRead()
    {
        Assert.Null(TotkSurface.Read(Material("_a0=A_Alb _n0=dummy"))!.Normal);
        Assert.Null(TotkSurface.Read(Material("_a0=A_Alb") with { ShaderArchive = "terrain" }));
        Assert.Null(GameSurfaces.Read(TextureGame.Oot, Material("_a0=A_Alb")));
        Assert.Null(GameSurfaces.Read(null, Material("_a0=A_Alb")));
    }
}
