using System.Numerics;
using static BfresStudio.Core.Tests.TotkMaterials;

namespace BfresStudio.Core.Tests;

public sealed class TotkColourTests
{
    // Hair: the colour is the material's, and the picked texture is left to say what is see-through.
    [Fact]
    public void AConstantAlbedoIsTheMaterialsColourOfThatNumber()
    {
        Surface surface = TotkSurface.Read(With(Material("_a0=A_Alb", options: "o_albedo_color=101"), ("p_const_color1", "0.2 0.1 0")))!;
        Assert.Null(surface.Albedo);
        Assert.Equal(new Vector3(0.2f, 0.1f, 0), surface.Colour);
        Assert.Equal(new SurfaceMap("A_Alb", 3), surface.Opacity);
        Assert.Empty(surface.Dyes);
    }

    [Theory]
    [InlineData("o_material_behave=101 o_albedo_color=200", "", true)]
    [InlineData("o_albedo_color=200", "", true)]
    [InlineData("o_material_behave=101 o_albedo_color=200", "_e0=A_AO", true)]
    [InlineData("o_albedo_color=200", "_e0=A_Msk", false)]
    [InlineData("o_material_behave=101 o_albedo_color=200", "_t0=A_Red", false)]
    [InlineData("o_material_behave=101 o_albedo_color=202", "", false)]
    [InlineData("", "", false)]
    public void SkinTakesTheMaterialsSecondColourWhereItsFormulaDoes(string options, string mask, bool dyed)
    {
        Surface surface = TotkSurface.Read(With(Material($"_a0=A_Alb {mask}", options: options), ("p_const_color1", "0.1 0.05 0.01")))!;
        Assert.Equal(dyed ? [new SurfaceDye(new Vector3(0.1f, 0.05f, 0.01f))] : [], surface.Dyes);
    }

    [Fact]
    public void AFaceLaysItsOtherColoursOverItsSkinWhereItsMasksSay()
    {
        MaterialData face = With(Material("_a0=A_Alb _e0=A_AO _t0=A_Msk0 _a1=A_Msk1", options: "o_material_behave=101 o_albedo_color=203"),
            ("p_const_color1", "0.3 0.2 0.1"), ("p_const_color2", "0.2 0 0"), ("p_const_color3", "0.1 0.1 0.1"));
        Assert.Equal([new SurfaceDye(new Vector3(0.3f, 0.2f, 0.1f)), new SurfaceDye(new Vector3(0.2f, 0, 0), new SurfaceMap("A_Msk0")), new SurfaceDye(new Vector3(0.1f), new SurfaceMap("A_Msk1"))],
            TotkSurface.Read(face)!.Dyes);
    }

    [Theory]
    [InlineData("201", "", 1)]
    [InlineData("202", "", 2)]
    [InlineData("203", "", 3)]
    [InlineData("203", "o_enable_emission=True", 0)]
    public void AGarmentIsDyedByAsManyColoursAsItsValueIsPast200(string code, string emits, int dyes)
    {
        MaterialData garment = With(Material("_a0=A_Alb _e0=A_Msk0 _t0=A_Msk1 _a1=A_Msk2", options: $"o_albedo_color={code} {emits}"),
            ("p_const_color1", "1 0 0"), ("p_const_color2", "0 1 0"), ("p_const_color3", "0 0 1"));
        Assert.Equal(Enumerable.Range(0, dyes).Select(i => $"A_Msk{i}"), TotkSurface.Read(garment)!.Dyes.Select(d => d.Mask!.Texture));
    }

    // Colours are set while the game plays; until then they are white, and some hold glow strengths instead.
    [Theory]
    [InlineData("1 1 1")]
    [InlineData("447 451 1")]
    public void AColourThatIsWhiteOrBrighterDyesNothing(string colour) =>
        Assert.Empty(TotkSurface.Read(With(Material("_a0=A_Alb _e0=A_Msk", options: "o_albedo_color=201"), ("p_const_color1", colour)))!.Dyes);
}
