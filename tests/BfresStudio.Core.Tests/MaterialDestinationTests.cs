namespace BfresStudio.Core.Tests;

public sealed class MaterialDestinationTests
{
    private static ShapeData Shape(string name, int material) => new(name, material, [], [], [], [], default, default);

    private static MaterialData Material(string name) => new(name, "a", "s", [], [], 0, 0);

    private static readonly ModelDocument Document = new("m.bfres", "Switch", "10",
        [new ModelData("big", [Shape("a", 0), Shape("b", 1)], [Material("one"), Material("two")]), new ModelData("small", [Shape("c", 0)], [Material("only")])], [], [], null, []);

    [Fact]
    public void AMaterialIsAddedToTheSelectedObject()
    {
        MaterialDestination destination = new();
        destination.Add(0);
        MaterialPlacement meant = destination.Settle(Document, [new ShapeSelection(0, 1)]);
        Assert.False(destination.Replaces);
        Assert.Equal("b", Assert.Single(meant.Shapes).Name);
    }

    [Fact]
    public void ANameTheModelHasAsksToReplaceThatMaterial()
    {
        MaterialDestination destination = new();
        destination.Add(0);
        destination.Name = "two";
        Assert.Equal(1, destination.Settle(Document, []).Replaced);
        Assert.True(destination.Replaces);
        destination.ChooseReplaced(Document, 0);
        Assert.Equal("one", destination.Name);
    }

    [Fact]
    public void AnotherModelStartsTheChoicesOver()
    {
        MaterialDestination destination = new();
        destination.Replace(0, 1);
        destination.Move(1);
        Assert.Equal((1, 0, ""), (destination.Model, destination.Replacing, destination.Name));
        Assert.Equal("c", Assert.Single(destination.Settle(Document, []).Shapes).Name);
    }

    [Fact]
    public void ChoicesOutsideTheDocumentAreBroughtBack()
    {
        MaterialDestination destination = new();
        destination.Replace(5, 4);
        MaterialPlacement meant = destination.Settle(Document, []);
        Assert.Equal((0, 0, -1), (destination.Model, destination.Target, destination.Replacing));
        Assert.False(meant.Replaces);
    }

    [Fact]
    public void OnlyANameForANewMaterialFollowsThePick()
    {
        MaterialDestination destination = new();
        destination.Add(0);
        destination.Suggest(Document, "one");
        Assert.Equal("one_1", destination.Name);
        destination.Browse(Document);
        Assert.Equal("", destination.Name);
        destination.Name = "two";
        destination.Browse(Document);
        Assert.Equal("two", destination.Name);
    }

    [Fact]
    public void TheEditGoesToTheChosenModel()
    {
        MaterialCatalogue catalogue = new([new MaterialKind("k", "a", "s", new Dictionary<string, string>(), [], 1, new Dictionary<int, int>())], ["Model/M.bfres"],
            [new MaterialEntry(0, 0, "key", "only", 0)], [[]]);
        MaterialDestination destination = new();
        destination.Replace(1, 0);
        Assert.Equal(1, Assert.IsType<ReplaceMaterialWith>(destination.Edit(Document, catalogue, catalogue.Entries[0])).Model);
        CataloguePreviewRequest picture = destination.OnModel(Document, catalogue, catalogue.Entries[0], "M.bfres");
        Assert.Equal(("only", 1), (picture.Material, picture.TargetModel));
    }
}
