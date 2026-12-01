namespace BfresStudio.Core.Tests;

public sealed class AlbedoPickerTests
{
    private static MaterialData Material(params (string Sampler, string Texture)[] textures) =>
        new("m", "", "", [], [.. textures.Select(t => new MaterialTexture(t.Sampler, t.Texture))], 0, 0);

    [Fact]
    public void TheSamplerCalledA0WinsOverTheTextureNames()
    {
        Assert.Equal("body", AlbedoPicker.Pick(Material(("_n0", "body_nrm"), ("_a0", "body"), ("_a1", "other_alb"))));
    }

    [Fact]
    public void ABotwMaterialsAssignedColourTextureWinsOverTheSamplerCalledA0()
    {
        MaterialData face = Material(("_a0", "UMii_Hylia_Lash_000_Alb"), ("_a2", "UMii_Hylia_Face_M_000_Alb")) with { ShadingModel = "uking_mat", SamplerAssigns = [new("_a0", "_a2")] };

        Assert.Equal("UMii_Hylia_Face_M_000_Alb", AlbedoPicker.Pick(face));
        Assert.Equal("UMii_Hylia_Lash_000_Alb", AlbedoPicker.Pick(face with { ShadingModel = "material" }));
    }

    [Fact]
    public void ABotwMaterialGivingItsFirstColourAnotherKindOfMapKeepsTheSamplerCalledA0()
    {
        MaterialData ice = Material(("_a0", "Ice_Alb"), ("_n0", "Ice_Nrm")) with { ShadingModel = "uking_mat", SamplerAssigns = [new("_a0", "_n0")] };

        Assert.Equal("Ice_Alb", AlbedoPicker.Pick(ice));
    }

    [Fact]
    public void WithoutA0ATextureNamedLikeAnAlbedoIsPicked()
    {
        Assert.Equal("Link_Face_Alb", AlbedoPicker.Pick(Material(("_s0", "Link_Face_Spm"), ("x", "Link_Face_Alb"))));
    }

    [Fact]
    public void WithoutAnyHintTheFirstTextureThatIsNotAnotherKindOfMapIsPicked()
    {
        Assert.Equal("stone", AlbedoPicker.Pick(Material(("a", "stone_nrm"), ("b", "stone"))));
    }

    [Fact]
    public void ADummyPlaceholderIsNeverPickedAndNoTexturesGivesNothing()
    {
        Assert.Null(AlbedoPicker.Pick(Material(("_a0", "dummy"))));
        Assert.Null(AlbedoPicker.Pick(Material()));
    }
}
