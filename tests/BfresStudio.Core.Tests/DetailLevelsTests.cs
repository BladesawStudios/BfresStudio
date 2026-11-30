using System.Numerics;

namespace BfresStudio.Tests;

public sealed class DetailLevelsTests
{
    private static ShapeData Shape(string name, params float[] levels) =>
        new(name, 0, new float[9], new float[9], new float[6], [0, 1, 2], Vector3.Zero, Vector3.Zero, Levels: levels.Length == 0 ? null : levels);

    private static ModelData Model(params ShapeData[] shapes) => new("m", shapes, [], []);

    private static NewShape New(string name) => new(name, 0, new float[9], [], [], [0, 1, 2]);

    private static IReadOnlyList<float>[] Levels(ModelData model, params string[] names)
    {
        ModelEdit edit = new Batch("Replace", [new DeleteShape(0, 0), new AddShapes(0, [.. names.Select(New)], 0)]);
        Batch given = Assert.IsType<Batch>(DetailLevels.Given(edit, model));
        return [.. Assert.IsType<AddShapes>(given.Edits[1]).Shapes.Select(s => s.Levels!)];
    }

    [Fact]
    public void AnObjectTakesTheLevelsOfTheOneItReplaces()
    {
        ModelData model = Model(Shape("body", 0.5f, 0.2f), Shape("eye"), Shape("hair", 0.3f));
        var levels = Levels(model, "body", "eye");
        Assert.Equal([0.5f, 0.2f], levels[0]);
        Assert.Empty(levels[1]);
    }

    [Fact]
    public void AnyOtherObjectTakesTheLevelsMostObjectsHave()
    {
        ModelData model = Model(Shape("a", 0.5f), Shape("b", 0.3f), Shape("c", 0.2f), Shape("d"));
        Assert.Equal([0.3f], Levels(model, "new")[0]);
    }

    [Fact]
    public void AModelWhoseObjectsHaveNoneGainsNone() => Assert.Empty(Levels(Model(Shape("a"), Shape("b")), "new")[0]);

    [Fact]
    public void AModelWithNoObjectsGivesNone() => Assert.Empty(DetailLevels.Usual(Model()));
}
