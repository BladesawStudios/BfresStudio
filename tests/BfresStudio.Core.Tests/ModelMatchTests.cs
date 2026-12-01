using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class ModelMatchTests
{
    private static ModelData Model(string name, string bone, params string[] shapes) => new(name,
        [.. shapes.Select(s => new ShapeData(s, 0, [], [], [], [], default, default))], [], [new BoneData(bone, -1, Vector3.Zero, default, Vector3.One, Vector3.Zero)]);

    private static readonly ModelDocument Document = new("m.bfres", "Switch", "10",
        [Model("a", "Root", "Body"), Model("b", "Root", "Body", "Lid"), Model("c", "Hinge", "Body", "Lid")], []);

    private static int Best(int preferred, params string[] names) => ModelMatch.Best(Document, names.ToHashSet(), preferred);

    [Fact]
    public void TheModelWithTheMostObjectsAmongTheNamesIsMeant() => Assert.Equal(1, Best(0, "Body", "Lid", "Root"));

    [Fact]
    public void BonesDecideBetweenModelsOfTheSameObjects() => Assert.Equal(2, Best(0, "Body", "Lid", "Hinge"));

    [Fact]
    public void ThePreferredModelIsTakenWhereItDoesAsWellAsAny()
    {
        Assert.Equal(2, Best(2, "Body", "Lid"));
        Assert.Equal(1, Best(0, "Body", "Lid"));
        Assert.Equal(1, Best(1, "Nothing"));
        Assert.Equal(0, Best(7, "Nothing"));
    }

    [Fact]
    public void ADocumentWithoutModelsGivesTheFirstPlace() => Assert.Equal(0, ModelMatch.Best(new ModelDocument("x", "", "", [], []), new HashSet<string>(), 3));
}
