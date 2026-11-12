namespace BfresStudio.Core.Tests;

public sealed class SamplerHintsTests
{
    [Theory]
    [InlineData("_rgh0", "Roughness")]
    [InlineData("rgh0", "Roughness")]
    [InlineData("_a1", "Albedo")]
    [InlineData("_Gn0", "General-purpose map")]
    [InlineData("tera_bake_ao", "Terrain sampler")]
    public void NamesAreExplained(string sampler, string title) => Assert.Equal(title, SamplerHints.Find(sampler)?.Title);

    [Fact]
    public void LayerIsTheTrailingNumber()
    {
        Assert.Equal(1, SamplerHints.LayerOf("_n1"));
        Assert.Equal(-1, SamplerHints.LayerOf("tera_height"));
        Assert.Null(SamplerHints.Find("zzz_unknown"));
    }
}
