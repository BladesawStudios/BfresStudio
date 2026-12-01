using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class MaterialFramingTests
{
    private static ShapeData Shape(int material, params Vector3[] places) =>
        new("s", material, [.. places.SelectMany(p => new[] { p.X, p.Y, p.Z })], [], [], [0, 1, 2], places.Aggregate(Vector3.Min), places.Aggregate(Vector3.Max));

    // A small shape far from the origin, beside a large one of another material.
    private static readonly ModelData Model = new("m",
        [Shape(0, new(40f, 2f, 0f), new(40.4f, 2f, 0f), new(40.2f, 2.1f, 0.3f)), Shape(1, new(-60f, 0f, -60f), new(60f, 0f, -60f), new(0f, 80f, 60f))], []);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TheShapesUsingAMaterialFillTheMiddleOfItsPicture(int material)
    {
        OrbitCamera camera = MaterialFraming.Of(Model, material)!;
        Matrix4x4 viewProjection = camera.View * camera.Projection(1f);
        float[] places = Model.Shapes[material].Positions;
        Vector2[] seen = [.. Enumerable.Range(0, 3).Select(v => Vector4.Transform(new Vector4(places[v * 3], places[v * 3 + 1], places[v * 3 + 2], 1f), viewProjection))
            .Select(c => new Vector2(c.X, c.Y) / c.W)];
        Vector2 min = seen.Aggregate(Vector2.Min), max = seen.Aggregate(Vector2.Max);
        Assert.Equal(0f, (min.X + max.X) / 2f, 2);
        Assert.Equal(0f, (min.Y + max.Y) / 2f, 2);
        Assert.Equal(1f / OrbitCamera.FitRoom, seen.Max(at => MathF.Max(MathF.Abs(at.X), MathF.Abs(at.Y))), 2);
    }

    [Fact]
    public void AMaterialNoShapeUsesHasNoFraming() => Assert.Null(MaterialFraming.Of(Model, 2));
}
