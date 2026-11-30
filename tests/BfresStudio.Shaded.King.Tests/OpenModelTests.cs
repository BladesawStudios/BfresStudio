namespace BfresStudio.Shaded.King.Tests;

public sealed class OpenModelTests
{
    private static ModelDocument Document(params string[] materials) =>
        new("m.bfres", "Switch", "10", [new ModelData("m", [], [.. materials.Select(m => new MaterialData(m, "a", "s", [], [], 0, 0))])], [], [], null, []);

    [Fact]
    public void AModelIsTakenUpOnce()
    {
        OpenModel model = new();
        PreparedState loaded = PreparedState.Of(Document("one"));
        Assert.False(model.TakeUp(null));
        Assert.True(model.TakeUp(loaded));
        Assert.False(model.TakeUp(loaded));
        Assert.Same(loaded, model.State);
    }

    [Fact]
    public void ARefusalStandsUntilADocumentIsCovered()
    {
        OpenModel model = new();
        ModelDocument first = Document("one"), more = Document("one", "two");
        model.TakeUp(PreparedState.Of(first));
        Assert.False(model.Covers(more, out _));
        model.Refuse(more);
        Assert.True(model.Refused(more));
        Assert.True(model.Covers(first, out bool pardons));
        Assert.True(pardons);
        Assert.False(model.Refused(more));
        Assert.True(model.Covers(first, out pardons));
        Assert.False(pardons);
    }

    [Fact]
    public void NothingIsCoveredOnceForgotten()
    {
        OpenModel model = new();
        ModelDocument document = Document("one");
        model.TakeUp(PreparedState.Of(document));
        model.Covers(document, out _);
        model.Forget();
        Assert.False(model.Covers(document, out _));
        Assert.Null(model.State);
    }
}
