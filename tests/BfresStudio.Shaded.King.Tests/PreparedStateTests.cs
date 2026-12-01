namespace BfresStudio.Shaded.King.Tests;

public sealed class PreparedStateTests
{
    private static ModelDocument Document(params string[] materials) =>
        new("m.bfres", "Switch", "10", [new ModelData("m", [], [.. materials.Select(m => new MaterialData(m, "a", "s", [], [], 0, 0))])], [], [], null, []);

    [Fact]
    public void ItCoversTheDocumentUntilSomethingIsAdded()
    {
        PreparedState state = PreparedState.Of(Document("one", "two"));
        Assert.True(state.Covers(Document("one")));
        Assert.False(state.Covers(Document("one", "three")));
        Assert.True(state.Has("m", "two"));
        Assert.False(state.Has("m", "three"));
        Assert.False(state.Has("other", "two"));
    }
}
