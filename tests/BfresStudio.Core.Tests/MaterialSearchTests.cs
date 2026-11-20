namespace BfresStudio.Core.Tests;

public sealed class MaterialSearchTests
{
    private static MaterialCatalogue Sample()
    {
        MaterialKind skin = new("a", "arc", "Skin", new Dictionary<string, string>(), ["_a0"], ["_p0", "_n0", "_u0", "_w0"], 2, new Dictionary<int, int> { [2] = 1, [4] = 1 });
        MaterialKind plain = new("b", "arc", "Standard", new Dictionary<string, string>(), ["_a0"], ["_p0", "_n0", "_u0"], 5, new Dictionary<int, int> { [0] = 3, [1] = 2 });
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
        Assert.Equal(3, search.Run("", null, null, false).Count);
        // "face" is a whole part of Mt_Face and only inside Mt_RockSurface, so both match and the whole-part match comes first.
        IReadOnlyList<MaterialMatch> face = search.Run("face", null, null, false);
        Assert.Equal(2, face.Count);
        Assert.Equal(0, face[0].Entry);
        Assert.Equal(2, search.Run("@link", null, null, false).Count);
        Assert.Single(search.Run("rock", null, null, false));
        Assert.Empty(search.Run("face body", null, null, false));
        Assert.Equal(["Player_Link", "Rock_A"], search.Models("").Select(m => m.Model));
    }

    [Fact]
    public void AMaterialNeedsASkinCountTheGameUsesItWith()
    {
        MaterialSearch search = new(Sample());
        // An object with no bones fits the kind the game has with none; one with three bones fits the kind that has two to four.
        IReadOnlyList<MaterialMatch> rigid = search.Run("", 0, null, false);
        Assert.Equal(3, rigid.Count);
        Assert.False(rigid[^1].Compatible);
        Assert.Equal(2, search.Run("", 0, null, true).Count);
        Assert.Equal([0], search.Run("", 3, null, true).Select(m => m.Entry));
        Assert.Empty(search.Run("", 6, null, true));
    }
}
