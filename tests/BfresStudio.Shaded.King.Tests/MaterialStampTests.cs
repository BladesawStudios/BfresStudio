using System.Numerics;

namespace BfresStudio.Shaded.King.Tests;

public sealed class MaterialStampTests
{
    private static readonly MaterialData Material = new("mat", "a", "s", [], [], 0, 0);
    private static readonly ShapeData Shape = new("shape", 0, [], [], [], [0, 1, 2], Vector3.Zero, Vector3.One);

    private static PreparedState State() => PreparedState.Of(new ModelDocument("m.bfres", "Switch", "10", [], [], [], null, []));

    [Fact]
    public void ItStaysWhileTheModelTheMaterialAndItsShapesDo()
    {
        PreparedState state = State();
        ShapeData elsewhere = Shape with { MaterialIndex = 1 };
        Assert.Equal(MaterialStamp.Of(state, new ModelData("m", [Shape], [Material]), 0), MaterialStamp.Of(state, new ModelData("m", [Shape, elsewhere], [Material]), 0));
    }

    [Fact]
    public void ItDiffersWhenOneOfThemDoes()
    {
        PreparedState state = State();
        MaterialStamp drawn = MaterialStamp.Of(state, new ModelData("m", [Shape], [Material]), 0);
        Assert.NotEqual(drawn, MaterialStamp.Of(null, new ModelData("m", [Shape], [Material]), 0));
        Assert.NotEqual(drawn, MaterialStamp.Of(state, new ModelData("m", [Shape], [Material with { Visible = false }]), 0));
        Assert.NotEqual(drawn, MaterialStamp.Of(state, new ModelData("m", [], [Material]), 0));
    }
}
