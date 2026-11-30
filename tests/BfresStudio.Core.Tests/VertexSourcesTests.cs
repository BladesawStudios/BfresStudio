using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class VertexSourcesTests
{
    [Fact]
    public void AVertexStandsForThoseAtItsPlaceThenThoseWithItsCoordinatesThenTheNearest()
    {
        // Two vertices at one place, told apart by their coordinates, and one apart from them.
        ShapeData was = new("s", 0, [0, 0, 0, 0, 0, 0, 4, 0, 0], [], [0, 0, 1, 0, 0.5f, 0.5f], [0, 1, 2], default, default);
        ImportedMesh now = new()
        {
            Name = "s", MaterialIndex = 0, Positions = [new(0, 0, 0), new(9, 0, 0), new(5, 0, 0)], Normals = [], Uvs = [[new(1, 0), new(0, 0), new(7, 7)]], Colors = [],
            Influences = 0, BoneIndices = [], Weights = [], RigidBone = -1, Indices = [0, 1, 2],
        };
        Assert.Equal([[1, 0], [0], [2]], VertexSources.Of(was, now));
    }
}
