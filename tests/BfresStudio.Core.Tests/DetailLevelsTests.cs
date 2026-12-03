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

    private static IReadOnlyList<float>[] LevelsOf(ModelData model, int count, params string[] names)
    {
        ModelEdit edit = new Batch("Replace", [new DeleteShape(0, 0), new AddShapes(0, [.. names.Select(New)], 0)]);
        Batch given = Assert.IsType<Batch>(DetailLevels.Given(edit, model, count));
        return [.. Assert.IsType<AddShapes>(given.Edits[1]).Shapes.Select(s => s.Levels!)];
    }

    [Fact]
    public void ACountOverridesWhatTheFileHas()
    {
        ModelData lost = Model(Shape("body", 0.5f), Shape("eye", 0.5f));
        IReadOnlyList<float> three = LevelsOf(lost, 3, "body")[0];
        Assert.Equal([0.395f, 0.29f], three.Skip(1).Select(s => MathF.Round(s, 3)));
        Assert.Equal(0.5f, LevelsOf(lost, 2, "new")[0][0]);
        Assert.Equal([0.5f], LevelsOf(Model(Shape("a", 0.5f, 0.2f, 0.1f)), 1, "a")[0]);
        Assert.Empty(LevelsOf(Model(Shape("a", 0.5f)), 0, "a")[0]);
    }

    [Fact]
    public void ACountOnAFileWithNoLevelsStepsDownAsTheGamesDo()
    {
        Assert.Equal([0.25f], DetailLevels.Shares([], 1).Select(s => MathF.Round(s, 3)));
        Assert.Equal([0.7f, 0.4f], DetailLevels.Shares([], 2).Select(s => MathF.Round(s, 3)));
        float[] nine = [.. DetailLevels.Shares([], 9)];
        Assert.Equal(0.895f, nine[0], 0.001f);
        Assert.Equal(0.05f, nine[^1], 0.01f);
        Assert.Equal(nine.Order(), nine.OrderDescending().Reverse());
    }

    [Fact]
    public void ACountIsKeptInRangeAndSharesNeverVanish()
    {
        Assert.Equal(DetailLevels.MostLevels, LevelsOf(Model(Shape("a")), 99, "a")[0].Count);
        Assert.Empty(LevelsOf(Model(Shape("a", 0.5f)), -4, "a")[0]);
        Assert.All(DetailLevels.Shares([0.01f], 6), share => Assert.True(share == 0.01f));
    }
}
