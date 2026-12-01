namespace BfresStudio.Shaded.King.Tests;

public sealed class CataloguePreviewModelTests
{
    private static ModelData Model(string name, string material) => new(name, [], [new MaterialData(material, "a", "s", [], [], 0, 0)]);

    [Fact]
    public void AMaterialIsSeenOnTheFirstModelThatHasIt()
    {
        ModelDocument document = new("m.bfres", "Switch", "10", [Model("a", "one"), Model("b", "two"), Model("c", "two")], [], [], null, []);
        Assert.Equal(1, CataloguePreviewModel.Holding(document, "two"));
        Assert.Equal(0, CataloguePreviewModel.Holding(document, "three"));
    }
}
