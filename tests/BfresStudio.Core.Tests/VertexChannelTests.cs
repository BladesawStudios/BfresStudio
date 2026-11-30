namespace BfresStudio.Core.Tests;

public sealed class VertexChannelTests
{
    [Fact]
    public void ColoursComeFirstThenFurtherCoordinatesAndTheLightmapsLast() =>
        Assert.Equal(["_c0", "_c1", "_u1", "_u3", "bake"], VertexChannel.Ordered(["bake", "_u3", "_p0", "_u0", "_c1", "_t0", "_u1", "_c0", "_i0"]));

    [Fact]
    public void AColourHasFourValuesAVertexAndCoordinatesTwo()
    {
        Assert.Equal(4, new VertexChannel("_c1", []).Width);
        Assert.Equal(2, new VertexChannel("bake", []).Width);
    }

    [Fact]
    public void AnObjectThatStatesOnlyASecondSetOfCoordinatesHasThat()
    {
        ShapeData shape = new("s", 0, [], [], [], [], default, default, Uvs1: [1, 2]);
        Assert.Equal("_u1", Assert.Single(VertexChannel.Of(shape)).Name);
    }
}
