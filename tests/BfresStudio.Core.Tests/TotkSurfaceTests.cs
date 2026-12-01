using System.Numerics;
using static BfresStudio.Core.Tests.TotkMaterials;

namespace BfresStudio.Core.Tests;

public sealed class TotkSurfaceTests
{
    [Fact]
    public void ASpmGivesItsRedToTheShineAndItsGreenToTheMetal()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm _s0=A_Spm", "_a0=_a0 _s0=_s0 _n0=_n0",
            "o_metal_color=1 o_metal_channel=20 o_specmask_scaler=1 o_specular_channel=10"))!;
        Surface expected = new(new SurfaceMap("A_Alb"), new SurfaceMap("A_Nrm"), new SurfaceMap("A_Spm", 0), new SurfaceMap("A_Spm", 1), new SurfaceMap("A_Alb", 3));
        Assert.Equal(expected, surface);
    }

    [Fact]
    public void AnAlbedoPickedForAComputedColourIsLaidOnAsItsSlotIs()
    {
        MaterialData material = Material("_a0=A_Alb", options: "o_albedo_color=207 o_texture0_texcoord=1 o_texcoord1_srt=0") with { Params = [new("p_tex_srt0", new Vector4(2, 2, 0, 0))] };
        SurfaceMap? albedo = TotkSurface.Read(material)!.Albedo;
        Assert.Equal(new SurfaceMap("A_Alb", Uv: 1) { Transform = TextureMatrix.Of(0, new Vector2(2, 2), 0, Vector2.Zero) }, albedo);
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

    [Theory]
    [InlineData("o_material_behave=1 o_metal_color=3", true)]
    [InlineData("o_material_behave=1 o_metal_color=0", false)]
    [InlineData("o_material_behave=101 o_metal_color=3", false)]
    public void AMaterialThatBehavesAsMetalIsMetalAllOver(string options, bool all)
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _s0=A_Spm", options: options))!;
        Assert.Equal((all, (SurfaceMap?)null), (surface.AllMetal, surface.Metal));
    }

    // Occlusion is read only where it is turned on and comes from a slot.
    [Theory]
    [InlineData("o_enable_ao=1 o_ao_color=4", true)]
    [InlineData("o_ao_color=4", false)]
    [InlineData("o_enable_ao=1 o_ao_color=300", false)]
    public void OcclusionIsTheSlotTheMaterialNamesWithItTurnedOn(string options, bool read)
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _t0=A_AO", options: options))!;
        Assert.Equal(read ? new SurfaceMap("A_AO") : null, surface.Occlusion);
    }

    [Fact]
    public void APlaceholderTextureAndAnotherShaderAreNotRead()
    {
        Assert.Null(TotkSurface.Read(Material("_a0=A_Alb _n0=dummy"))!.Normal);
        Assert.Null(TotkSurface.Read(Material("_a0=A_Alb") with { ShaderArchive = "terrain" }));
        Assert.Null(GameSurfaces.Read(TextureGame.Oot, Material("_a0=A_Alb")));
        Assert.Null(GameSurfaces.Read(null, Material("_a0=A_Alb")));
    }
}
