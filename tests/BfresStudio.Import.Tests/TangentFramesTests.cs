namespace BfresStudio.Import.Tests;

public sealed class TangentFramesTests
{
    [Fact]
    public void ATangentRunsAlongUAndTheBitangentAcrossIt()
    {
        float[] positions = [0, 0, 0, 1, 0, 0, 0, 1, 0], normals = [0, 0, 1, 0, 0, 1, 0, 0, 1];
        float[] tangents = TangentFrames.Tangents(positions, normals, [0, 0, 1, 0, 0, 1], [0, 1, 2]);
        Assert.Equal([1f, 0f, 0f, 1f], tangents[..4]);
        Assert.Equal([0f, 1f, 0f, 1f], TangentFrames.Bitangents(normals, tangents)[..4]);
    }
}
