using System.Numerics;

namespace BfresStudio.Tests;

public sealed class MeshSimplifierTests
{
    // A flat square of cells by cells quads on the XY plane, one unit wide, facing +Z.
    private static (SurfaceVertices Vertices, uint[] Indices) Sheet(int cells)
    {
        int side = cells + 1;
        float[] positions = new float[side * side * 3], normals = new float[side * side * 3], uvs = new float[side * side * 2];
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                int v = y * side + x;
                (positions[v * 3], positions[v * 3 + 1], normals[v * 3 + 2]) = ((float)x / cells, (float)y / cells, 1f);
                (uvs[v * 2], uvs[v * 2 + 1]) = ((float)x / cells, (float)y / cells);
            }

        List<uint> indices = [];
        for (int y = 0; y < cells; y++)
            for (int x = 0; x < cells; x++)
            {
                uint a = (uint)(y * side + x), b = a + 1, c = a + (uint)side + 1, d = a + (uint)side;
                indices.AddRange([a, b, c, a, c, d]);
            }

        return (new SurfaceVertices(positions, normals, uvs), [.. indices]);
    }

    private static Vector3 At(SurfaceVertices mesh, uint v) => new(mesh.Positions[v * 3], mesh.Positions[v * 3 + 1], mesh.Positions[v * 3 + 2]);

    // The area the triangles cover where they face +Z; a triangle facing away counts against it.
    private static float Facing(SurfaceVertices mesh, uint[] indices) =>
        Enumerable.Range(0, indices.Length / 3).Sum(t => Vector3.Cross(At(mesh, indices[t * 3 + 1]) - At(mesh, indices[t * 3]), At(mesh, indices[t * 3 + 2]) - At(mesh, indices[t * 3])).Z / 2f);

    [Theory]
    [InlineData(64)]
    [InlineData(16)]
    [InlineData(2)]
    public void AFlatSheetKeepsItsOutlineWithFewerTriangles(int wanted)
    {
        var (mesh, indices) = Sheet(16);
        uint[] reduced = MeshSimplifier.Reduce(mesh, indices, wanted);
        Assert.InRange(reduced.Length / 3, 1, wanted);
        Assert.All(reduced, i => Assert.InRange(i, 0u, (uint)mesh.Count - 1));
        Assert.Equal(1f, Facing(mesh, reduced), 4);
        Assert.All(Enumerable.Range(0, reduced.Length / 3), t => Assert.True(Facing(mesh, reduced[(t * 3)..(t * 3 + 3)]) > 0f));
    }

    [Fact]
    public void TheSameMeshIsReducedTheSameWay()
    {
        var (mesh, indices) = Sheet(8);
        Assert.Equal(MeshSimplifier.Reduce(mesh, indices, 20), MeshSimplifier.Reduce(mesh, indices, 20));
    }

    // Two sheets side by side whose shared edge is stated twice, with different texture coordinates.
    [Fact]
    public void ASeamStaysClosedAndKeepsEachSidesVertices()
    {
        var (half, indices) = Sheet(6);
        int n = half.Count;
        float[] positions = [.. half.Positions, .. half.Positions.Select((p, i) => i % 3 == 0 ? p + 1f : p)];
        float[] uvs = [.. half.Uvs, .. half.Uvs.Select((u, i) => i % 2 == 0 ? u + 5f : u)];
        SurfaceVertices mesh = new(positions, [.. half.Normals, .. half.Normals], uvs);
        uint[] reduced = MeshSimplifier.Reduce(mesh, [.. indices, .. indices.Select(i => i + (uint)n)], 24);
        Assert.InRange(reduced.Length / 3, 1, 24);
        Assert.Equal(2f, Facing(mesh, reduced), 4);
        Assert.All(Enumerable.Range(0, reduced.Length / 3), t => Assert.Single(reduced[(t * 3)..(t * 3 + 3)].Select(i => i < n).Distinct()));
    }

    // Leaves and the like are many pieces that share no vertex, so reaching a count means pieces go.
    [Fact]
    public void SeparatePiecesGiveWayUntilTheCountIsReached()
    {
        float[] positions = [.. Enumerable.Range(0, 20).SelectMany(i => new float[] { i * 3, 0, 0, i * 3 + 1, 0, 0, i * 3 + 1, 1, 0, i * 3, 1, 0 })];
        uint[] indices = [.. Enumerable.Range(0, 20).SelectMany(i => new[] { 0, 1, 2, 0, 2, 3 }.Select(k => (uint)(i * 4 + k)))];
        uint[] reduced = MeshSimplifier.Reduce(new SurfaceVertices(positions, [], []), indices, 8);
        Assert.InRange(reduced.Length / 3, 1, 8);
        Assert.InRange(MeshSimplifier.Reduce(new SurfaceVertices(positions, [], []), indices, 0).Length / 3, 1, 1);
    }

    [Fact]
    public void ATriangleThatNamesAMissingVertexIsRefused() => Assert.Throws<ArgumentException>(() => MeshSimplifier.Reduce(new SurfaceVertices(new float[9], [], []), [0, 1, 3], 1));
}
