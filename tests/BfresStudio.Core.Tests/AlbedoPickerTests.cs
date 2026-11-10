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
