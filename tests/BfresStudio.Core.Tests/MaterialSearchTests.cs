namespace BfresStudio.Core.Tests;

public sealed class MaterialSearchTests
{
    private static MaterialCatalogue Sample()
    {
        MaterialKind skin = new("a", "arc", "Skin", new Dictionary<string, string>(), ["_a0"], ["_p0", "_n0", "_u0", "_w0"], 2);
        MaterialKind plain = new("b", "arc", "Standard", new Dictionary<string, string>(), ["_a0"], ["_p0", "_n0", "_u0"], 5);
        return new MaterialCatalogue([skin, plain], ["Model/Player_Link.bfres.zs", "Model/Rock_A.bfres.zs"],
        [
            new MaterialEntry(0, 0, "Mt_Face", "Mt_Face"),
            new MaterialEntry(1, 0, "Mt_Body", "Mt_Body"),
            new MaterialEntry(1, 1, "Mt_RockSurface", "Mt_RockSurface"),
        ]);
    }

    [Fact]
    public void WordsNarrowByMaterialAndModelName()
    {
        MaterialSearch search = new(Sample());
        Assert.Equal(3, search.Run("", null, false).Count);
        // "face" is a whole part of Mt_Face and only inside Mt_RockSurface, so both match and the whole-part match comes first.
        IReadOnlyList<MaterialMatch> face = search.Run("face", null, false);
        Assert.Equal(2, face.Count);
        Assert.Equal(0, face[0].Entry);
        Assert.Equal(2, search.Run("@link", null, false).Count);
        Assert.Single(search.Run("rock", null, false));
        Assert.Empty(search.Run("face body", null, false));
        Assert.Equal(["Player_Link", "Rock_A"], search.Models("").Select(m => m.Model));
    }

    [Fact]
    public void AMaterialNeedsTheVertexDataItsShaderReads()
    {
        MaterialSearch search = new(Sample());
        string[] noWeights = ["_p0", "_n0", "_u0"];
        IReadOnlyList<MaterialMatch> all = search.Run("", noWeights, false);
        Assert.Equal(3, all.Count);
        Assert.False(all[^1].Compatible);
        Assert.Equal(2, search.Run("", noWeights, true).Count);
    }
}
