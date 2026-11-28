using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class MaterialPlacementTests
{
    private static ShapeData Shape(string name, int material, int skin, params string[] attributes) => new(name, material, [], [], [], [], Vector3.Zero, Vector3.Zero, attributes, SkinCount: skin);

    private static MaterialData Material(string name) => new(name, "arc", "Standard", [], [], 0, 0);

    private static readonly ModelData Model = new("m",
        [Shape("head", 0, 1, "_p0", "_n0"), Shape("body", 1, 4, "_p0", "_n0", "_u1"), Shape("tail", 1, 2, "_p0")],
        [Material("Mt_Head"), Material("Mt_Body")]);

    private static readonly MaterialKind Kind = new("a", "arc", "Skin", new Dictionary<string, string>(), ["_p0", "_t0"], 1, new Dictionary<int, int> { [4] = 1 });

    [Fact]
    public void AFreeNameAddsTheMaterialAndPutsItOnTheObject()
    {
        MaterialPlacement placement = MaterialPlacement.OnObject(Model, 0, 0, "Mt_New");
        Assert.False(placement.Replaces);
        Assert.Equal(["head"], placement.Shapes.Select(s => s.Name));
        Batch batch = Assert.IsType<Batch>(placement.Edit("f", "k", Kind));
        Assert.Equal(new AddMaterial(0, "f", "k", "Mt_New"), batch.Edits[0]);
        Assert.Equal(2, Assert.IsType<SetShapeMaterial>(batch.Edits[1]).Material);
    }

    [Fact]
    public void ReplacingAMaterialIsForEveryObjectThatUsesIt()
    {
        MaterialPlacement placement = MaterialPlacement.InPlaceOf(Model, 0, 1);
        Assert.Equal(["body", "tail"], placement.Shapes.Select(s => s.Name));
        Assert.Equal([2, 4], placement.SkinCounts!);
        Assert.Equal(["_p0"], placement.Attributes!);
        Assert.Equal(1, Assert.IsType<ReplaceMaterialWith>(placement.Edit("f", "k", Kind)).Material);
    }

    [Fact]
    public void ATakenNameReplacesThatMaterialAndLeavesTheObjectAlone()
    {
        MaterialPlacement placement = MaterialPlacement.OnObject(Model, 0, 0, " Mt_Body ");
        Assert.Equal(1, placement.Replaced);
        Assert.Equal(["body", "tail"], placement.Shapes.Select(s => s.Name));
        Assert.Equal(1, Assert.IsType<ReplaceMaterialWith>(placement.Edit("f", "k", Kind)).Material);
    }

    [Fact]
    public void AMaterialSuitsOnlyWhenEveryObjectItIsForCanTakeIt()
    {
        // The kind is the game's with four bones: the head's one bone cannot be raised to it, and the body's four and the tail's two can.
        Assert.False(MaterialPlacement.OnObject(Model, 0, 0, "Mt_New").Suits(Kind));
        Assert.True(MaterialPlacement.OnObject(Model, 0, 1, "Mt_New").Suits(Kind));
        Assert.True(MaterialPlacement.OnObject(Model, 0, 0, "Mt_Body").Suits(Kind));
        Assert.False(MaterialPlacement.OnObject(Model, 0, 1, "Mt_Head").Suits(Kind));
    }
}
