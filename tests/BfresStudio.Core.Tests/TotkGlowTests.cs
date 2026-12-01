using System.Numerics;
using static BfresStudio.Core.Tests.TotkMaterials;

namespace BfresStudio.Core.Tests;

public sealed class TotkGlowTests
{
    // Construct and Gleeok eyes: the value is computed, and what is glowing is the texture the material binds as _e0.
    [Theory]
    [InlineData("207", "0 1 0", "0 0 1", "0 1 0")]
    [InlineData("201", "1 1 1", "0 0 1", "0 0 1")]
    [InlineData("206", "0 1 0", "0 0 1", "0 0 3")]
    [InlineData("200", "4 2 0", "0 0 1", "4 2 0")]
    [InlineData("205", "4 2 0", "0 0 1", "3 1.5 0")]
    public void AComputedGlowTintsTheEmissionTexture(string code, string first, string second, string tint)
    {
        MaterialData material = With(Material("_a0=A_Alb _e0=A_Emm", "_n0=_e0", $"o_enable_emission=True o_emission_color={code}"), ("p_const_color0", first), ("p_const_color1", second));
        Assert.Equal(new SurfaceGlow(new SurfaceMap("A_Emm"), Rgb(tint)), TotkSurface.Read(material)!.Glow);
    }

    // Constructs keep a ring's strength in the second value, and everything with a mask for its glow in the first.
    [Theory]
    [InlineData("201", "", 2f)]
    [InlineData("202", "", 2f)]
    [InlineData("202", "o_material_behave=2", 5f)]
    [InlineData("207", "", 7f)]
    public void AGlowIsAsStrongAsTheValueItsFormulaUses(string code, string behave, float strength)
    {
        MaterialData material = With(Material("_a0=A_Alb _e0=A_Emm", options: $"o_enable_emission=True o_emission_color={code} {behave}"), ("p_const_color0", "1 0.5 0")) with
        {
            Params = [new("p_const_color0", new Vector4(1, 0.5f, 0, 1)), new("p_const_value0", new Vector4(2, 0, 0, 0)), new("p_const_value1", new Vector4(5, 0, 0, 0)), new("p_const_value2", new Vector4(7, 0, 0, 0))],
        };
        Assert.Equal(new Vector3(1, 0.5f, 0) * strength, TotkSurface.Read(material)!.Glow!.Tint);
    }

    [Fact]
    public void AnEmissionSamplerInTheFifthSlotMasksTheGlow()
    {
        SurfaceGlow glow = TotkSurface.Read(Material("_a0=A_Alb _e0=A_Emc _em0=A_Msk", "_t0=_em0", "o_enable_emission=True o_emission_color=201 o_texture4_texcoord=1"))!.Glow!;
        Assert.Equal(new SurfaceMap("A_Msk", Uv: 1), glow.Mask);
        Assert.Null(TotkSurface.Read(Material("_a0=A_Alb _e0=A_Emc _t0=A_Other", options: "o_enable_emission=True o_emission_color=201"))!.Glow!.Mask);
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

    // Eyelashes bind a glow texture that their own two values leave unlit.
    [Theory]
    [InlineData(101, 0f, 0f, false)]
    [InlineData(100, 0f, 0f, false)]
    [InlineData(101, 1f, 0f, true)]
    [InlineData(101, 0f, 1f, true)]
    [InlineData(2, 0f, 0f, true)]
    public void SkinAndHairAreDarkWhileTheirOwnTwoValuesAreZero(int behave, float fifth, float seventh, bool glows)
    {
        MaterialData material = Material("_a0=A_Alb _e0=A_Emm", options: $"o_enable_emission=True o_emission_color=201 o_material_behave={behave}") with
        {
            Params = [new("p_const_value0", new Vector4(1, 0, 0, 0)), new("p_const_value5", new Vector4(fifth, 0, 0, 0)), new("p_const_value7", new Vector4(seventh, 0, 0, 0))],
        };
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
    public void AGlowingSurfaceThatShowsWhatIsBehindItOnlyAddsItsGlow()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb", options: "o_albedo_color=400 o_enable_emission=1 o_emission_color=0"))!;
        Assert.Equal((null, Vector3.Zero, MaterialBlend.Additive), (surface.Albedo, surface.Colour, surface.Blend));
        Assert.Equal("A_Alb", surface.Glow!.Map.Texture);
    }
}
