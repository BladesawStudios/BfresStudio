namespace BfresStudio.Core.Tests;

public sealed class MaterialSettingTests
{
    private static MaterialSetting Numbers(string name, MaterialSettingKind kind, int count) => new(name, kind, [.. Enumerable.Range(0, count).Select(i => (double)i)], []);

    [Fact]
    public void ATextureMatrixShowsSixPartsByNameAndKeepsASeventhToItself()
    {
        MaterialSetting matrix = Numbers("tex_mtx0", MaterialSettingKind.TextureMatrix, 7);
        Assert.Equal((7, 6), (matrix.Count, matrix.Shown));
        Assert.Equal(["Mode", "Scale X", "Scale Y", "Rotation", "Shift X", "Shift Y"], Enumerable.Range(0, matrix.Shown).Select(matrix.Label));
    }

    [Fact]
    public void ValuesAreLabelledByPlaceUpToFourAndByNumberBeyond()
    {
        Assert.Equal("Y", Numbers("a", MaterialSettingKind.Float, 3).Label(1));
        Assert.Equal("6", Numbers("a", MaterialSettingKind.Float, 9).Label(5));
        Assert.Equal("1", Numbers("a", MaterialSettingKind.Int, 1).Label(0));
    }

    [Theory]
    [InlineData("ns_param_color0", MaterialSettingKind.Float, 3, true)]
    [InlineData("gsys_color_blend_const_color", MaterialSettingKind.Float, 4, true)]
    [InlineData("color_scale", MaterialSettingKind.Float, 1, false)]
    [InlineData("color_index", MaterialSettingKind.Int, 3, false)]
    [InlineData("tex_offset", MaterialSettingKind.Float, 4, false)]
    public void ThreeOrFourFloatsNamedForAColourAreOne(string name, MaterialSettingKind kind, int count, bool colour) => Assert.Equal(colour, Numbers(name, kind, count).IsColour);

    [Fact]
    public void ASettingHoldsAnotherWithTheSameKindAndValues()
    {
        MaterialSetting words = new("a", MaterialSettingKind.Text, [], ["x"]);
        Assert.True(words.Holds(words with { Words = ["x"] }));
        Assert.False(words.Holds(words with { Words = ["y"] }));
        Assert.Equal(1, words.Count);
        Assert.False(Numbers("a", MaterialSettingKind.Int, 2).Holds(Numbers("a", MaterialSettingKind.UInt, 2)));
    }
}
