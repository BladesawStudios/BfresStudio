namespace BfresStudio.Core.Tests;

public sealed class ViewVisibilityTests
{
    private static ShapeData Shape(string name, int material) => new(name, material, [], [], [], [], default, default);

    private static readonly ModelData Model = new("m", [Shape("a", 0), Shape("b", 0), Shape("c", 1)],
        [new MaterialData("one", "a", "s", [], [], 0, 0), new MaterialData("two", "a", "s", [], [], 0, 0)]);

    private static readonly ModelDocument Document = new("m.bfres", "Switch", "10", [Model, Model with { Name = "n" }], [], [], null, []);

    [Fact]
    public void AMaterialIsUnseenWhenEveryShapeOfItsModelThatUsesItIsHidden()
    {
        HashSet<ShapeSelection> shapes = [new(0, 0), new(1, 0), new(1, 1)];
        Assert.Equal([new MaterialSelection(1, 0)], Document.UnseenMaterials(new HashSet<MaterialSelection>(), shapes));
    }

    [Fact]
    public void AHiddenMaterialStaysUnseen() =>
        Assert.Equal([new MaterialSelection(1, 1)], Document.UnseenMaterials(new HashSet<MaterialSelection> { new(1, 1) }, new HashSet<ShapeSelection>()));
}
