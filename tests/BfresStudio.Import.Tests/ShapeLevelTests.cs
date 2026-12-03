using System.Numerics;
using BfresSharp;
using BfresSharp.Container;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;

namespace BfresStudio.Import.Tests;

public sealed class ShapeLevelTests
{
    private static byte[] Model(float height, uint version = 0x00050003)
    {
        ResFile file = BfresFile.Read(BfresImporterTests.Triangle(new Vector3(0, height, 0)));
        file.Version = new BfresVersion(BfresPlatform.Switch, version);
        ResModel model = file.Models.Values[0];
        model.Skeleton.MatrixToBoneList = [0];
        model.Skeleton.InverseModelMatrices = [new Matrix3x4(1, 0, 0, 0, 0, 1, 0, -height, 0, 0, 1, 0)];
        model.Skeleton.Bones.Values[0].SmoothMatrixIndex = 0;
        return BfresFile.Write(file);
    }

    private static NewShape Sheet(bool skinned, params float[] levels)
    {
        float[] positions = [.. Enumerable.Range(0, 81).SelectMany(v => new float[] { v % 9 / 4f, v / 9 / 4f, 0 })];
        float[] normals = [.. Enumerable.Range(0, 81).SelectMany(_ => new float[] { 0, 0, 1 })];
        float[] uvs = [.. Enumerable.Range(0, 81).SelectMany(v => new float[] { v % 9 / 8f, v / 9 / 8f })];
        uint[] indices = [.. Enumerable.Range(0, 64).SelectMany(q => new[] { 0, 1, 10, 0, 10, 9 }.Select(k => (uint)(q / 8 * 9 + q % 8 + k)))];
        NewSkin? skin = skinned ? new NewSkin(["root"], 2, new int[162], [.. Enumerable.Range(0, 162).Select(i => i % 2 == 0 ? 1f : 0f)]) : null;
        return new NewShape("Sheet", 0, positions, normals, uvs, indices, skin, Levels: levels);
    }

    private static (ResModel Model, Shape Shape, VertexBuffer Buffer, byte[] Saved) Added(byte[] file, NewShape shape)
    {
        ModelDocument document = BfresImporter.Read(file, "m.bfres");
        document.Editor!.Apply(document, new AddShapes(0, [shape], 0));
        byte[] saved = document.Editor.Write();
        ResModel model = BfresFile.Read(saved).Models.Values[0];
        Shape made = model.Shapes.Values[^1];
        return (model, made, model.VertexBuffers[made.VertexBufferIndex], saved);
    }

    [Fact]
    public void EachLevelHasItsOwnVerticesOneRunAfterAnother()
    {
        var (_, shape, buffer, saved) = Added(Model(0), Sheet(false, 0.5f, 0.25f));
        Assert.Equal(3, shape.Meshes.Count);
        uint next = 0;
        for (int level = 0; level < 3; level++)
        {
            Mesh mesh = shape.Meshes[level];
            uint[] drawn = ShapeReader.Indices(shape.Meshes[level], (int)buffer.VertexCount);
            Assert.Equal(next, mesh.FirstVertex);
            Assert.Equal(mesh.IndexCount, drawn.Length);
            Assert.Equal(next, drawn.Min());
            Assert.Equal(new SubMesh(0, (uint)mesh.IndexCount), Assert.Single(mesh.SubMeshes));
            next = drawn.Max() + 1;
        }

        Assert.Equal(buffer.VertexCount, next);
        Assert.Equal(128 * 3, shape.Meshes[0].IndexCount);
        Assert.InRange(shape.Meshes[1].IndexCount / 3, 32, 64);
        Assert.InRange(shape.Meshes[2].IndexCount / 3, 8, 32);
        ShapeData read = BfresImporter.Read(saved, "m.bfres").Models[0].Shapes[^1];
        Assert.Equal((int)buffer.VertexCount, read.VertexCount);
        Assert.Equal(2, read.Levels!.Count);
        Assert.Equal(0.5f, read.Levels[0], 1);
        // Texture coordinates follow position, so every copy must agree.
        Assert.All(Enumerable.Range(0, read.VertexCount), v => Assert.Equal(read.Positions[v * 3] / 2f, read.Uvs[v * 2], 4));
    }

    [Fact]
    public void ALevelHasABoxAndBeforeVersion10ARadius()
    {
        var (_, shape, _, _) = Added(Model(0), Sheet(false, 0.5f));
        Assert.Equal(4, shape.SubMeshBoundings.Count);
        Assert.All(shape.SubMeshBoundings, box => Assert.Equal(new Vector3(1, 1, 0), box.Center));
        Assert.All(shape.SubMeshBoundings, box => Assert.Equal(new Vector3(1, 1, 0), box.Extent));
        Assert.Equal(2, shape.Radii.Count);
        Assert.Equal(MathF.Sqrt(2), shape.Radii[0], 4);
        Assert.Empty(shape.BoundingRadii);
    }

    [Fact]
    public void ASmoothlySkinnedObjectIsMeasuredInItsBonesSpaces()
    {
        var (_, shape, _, _) = Added(Model(5, 0x000A0000), Sheet(true, 0.5f));
        // The bone is at height 5, so in bone space the sheet spans -5 to -3.
        Assert.All(shape.SubMeshBoundings, box => Assert.Equal(new Vector3(1, -4, 0), box.Center));
        Vector4 sphere = Assert.Single(shape.BoundingRadii);
        Assert.Equal(new Vector4(1, -4, 0, MathF.Sqrt(2)), sphere);
        Assert.Empty(shape.Radii);
    }

    [Fact]
    public void AnObjectAskedForNoLevelsHasOne()
    {
        var (_, shape, buffer, saved) = Added(Model(0), Sheet(false));
        Assert.Single(shape.Meshes);
        Assert.Equal(81u, buffer.VertexCount);
        Assert.Null(BfresImporter.Read(saved, "m.bfres").Models[0].Shapes[^1].Levels);
    }

    [Fact]
    public void UndoTakesTheLevelsBackOut()
    {
        ModelDocument document = BfresImporter.Read(Model(0), "m.bfres");
        byte[] before = document.Editor!.Write();
        document.Editor.Apply(document, new AddShapes(0, [Sheet(false, 0.5f)], 0));
        document.Editor.Undo();
        Assert.Equal(before, document.Editor.Write());
    }

    [Fact]
    public void LowerLevelsGetTangentsOfTheirOwnTriangles()
    {
        var (_, shape, buffer, _) = Added(Model(0), Sheet(false, 0.25f));
        float[] tangents = new float[(int)buffer.VertexCount * 3];
        ShapeReader.Attribute tangent = ShapeReader.Find(buffer, "_t0")!.Value;
        Span<uint> words = stackalloc uint[4];
        for (int v = 0; v < buffer.VertexCount; v++)
        {
            tangent.Read(v, words);
            ShapeReader.Store(tangents, v, 3, words);
        }

        Assert.All(ShapeReader.Indices(shape.Meshes[1], (int)buffer.VertexCount), v => Assert.Equal(1f, tangents[v * 3], 3));
    }

    private static ModelDocument WithSheet(params float[] levels)
    {
        ModelDocument document = BfresImporter.Read(Model(0), "m.bfres");
        return document.Editor!.Apply(document, new AddShapes(0, [Sheet(false, levels)], 0));
    }

    [Fact]
    public void RegeneratedLevelsReplaceTheOnesAnObjectHad()
    {
        ModelDocument document = WithSheet(0.5f);
        ModelDocument after = document.Editor!.Apply(document, new RegenerateLevels(0, 3));
        ShapeData sheet = after.Models[0].Shapes[^1];
        Assert.Equal(3, sheet.Levels!.Count);
        // The first level keeps the share it had, and the rest step down from it.
        Assert.Equal(0.5f, sheet.Levels[0], 1);
        Assert.True(sheet.Levels[0] > sheet.Levels[1] && sheet.Levels[1] > sheet.Levels[2]);
        Assert.Equal(128 * 3, sheet.Indices.Length);
        ShapeData read = BfresImporter.Read(after.Editor!.Write(), "m.bfres").Models[0].Shapes[^1];
        Assert.Equal(sheet.Levels.Count, read.Levels!.Count);
        Assert.Equal(sheet.VertexCount, read.VertexCount);
        Assert.All(Enumerable.Range(0, read.VertexCount), v => Assert.Equal(read.Positions[v * 3] / 2f, read.Uvs[v * 2], 4));
    }

    [Fact]
    public void RegeneratingToNoLevelsLeavesOneAndUndoBringsThemBack()
    {
        ModelDocument document = WithSheet(0.5f, 0.25f);
        byte[] before = document.Editor!.Write();
        ModelDocument none = document.Editor.Apply(document, new RegenerateLevels(0, 0));
        Assert.Null(none.Models[0].Shapes[^1].Levels);
        Assert.Equal(81, none.Models[0].Shapes[^1].VertexCount);
        byte[] flat = none.Editor!.Write();
        document.Editor.Undo();
        Assert.Equal(before, document.Editor.Write());
        document.Editor.Redo();
        Assert.Equal(flat, document.Editor.Write());
    }

    [Fact]
    public void RegeneratingNamedObjectsLeavesTheOthersAlone()
    {
        ModelDocument document = WithSheet(0.5f);
        document = document.Editor!.Apply(document, new AddShapes(0, [Sheet(false, 0.5f) with { Name = "Other" }], 0));
        ShapeData other = document.Models[0].Shapes[^1];
        ModelDocument after = document.Editor!.Apply(document, new RegenerateLevels(0, 2, [document.Models[0].Shapes.Count - 2]));
        Assert.Equal(2, after.Models[0].Shapes[^2].Levels!.Count);
        Assert.Equal(other.Levels, after.Models[0].Shapes[^1].Levels);
    }

    [Fact]
    public void RegeneratingAnObjectThatHasNothingToDoIsRefused()
    {
        ModelDocument document = BfresImporter.Read(Model(0), "m.bfres");
        Assert.Throws<InvalidOperationException>(() => document.Editor!.Apply(document, new RegenerateLevels(0, 2, [99])));
    }

    [Fact]
    public void RegeneratingWithNoCountKeepsEachObjectsNumberOfLevels()
    {
        ModelDocument document = WithSheet(0.5f, 0.25f, 0.1f);
        ModelDocument after = document.Editor!.Apply(document, new RegenerateLevels(0, null));
        Assert.Equal(3, after.Models[0].Shapes[^1].Levels!.Count);
    }
}
