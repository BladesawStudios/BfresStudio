using System.Buffers.Binary;
using System.Numerics;
using BfresSharp;
using BfresSharp.Container;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;

namespace BfresStudio.Import.Tests;

// A clustered object, whose vertices and triangles are packed in one block, is shown and exported like any other.
public sealed class ClusterShapeTests
{
    // One triangle of three positions in two bits an axis: the origin, one unit along X and one along Y.
    private static ClusterMesh Block()
    {
        const int Records = 0x54, Stride = 32, VertexBits = 6;
        byte[] data = new byte[Records + Stride + 8];
        Span<byte> bytes = data;
        BinaryPrimitives.WriteSingleLittleEndian(bytes[0x0C..], 0.5f);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[0x10..], 1);
        for (int level = 0; level < 16; level++) BinaryPrimitives.WriteUInt32LittleEndian(bytes[(0x14 + level * 4)..], 1);
        Span<byte> record = bytes[Records..];
        BinaryPrimitives.WriteUInt64LittleEndian(record[8..], (3UL << 42) | (3UL << 21) | 3);
        (record[0x12], record[0x13]) = (1, 3);
        BinaryPrimitives.WriteUInt32LittleEndian(record[0x14..], Stride << 4);
        BinaryPrimitives.WriteUInt32LittleEndian(record[0x18..], VertexBits);
        int bit = (Records + Stride) * 8;
        void Put(uint value, int width)
        {
            for (int i = 0; i < width; i++, bit++) data[bit / 8] |= (byte)(((value >> i) & 1) << (bit % 8));
        }

        foreach (uint step in new uint[] { 0, 0, 0, 2, 0, 0, 0, 2, 0 }) Put(step, 2);
        foreach (uint corner in new uint[] { 0, 1, 2 }) Put(corner, 2);
        byte[] header = new byte[ClusterMesh.HeaderLength];
        header[ClusterMesh.CountIndex] = 1;
        return new ClusterMesh { Header = header, Data = data, Offsets = [1], Sizes = [1] };
    }

    // The test triangle's file with its object clustered, its bone five units along X, and a second material.
    private static byte[] Model()
    {
        ResFile file = BfresFile.Read(BfresImporterTests.Triangle(new Vector3(5, 0, 0)));
        file.Version = new BfresVersion(BfresPlatform.Switch, 0x000A0000);
        ResModel model = file.Models.Values[0];
        model.VertexBuffers[0] = new VertexBuffer();
        Shape shape = model.Shapes.Values[0];
        (shape.Meshes, shape.Cluster, shape.Flags) = ([], Block(), 0x12);
        shape.SubMeshBoundings = [new Bounding(new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0))];
        shape.Radii = [];
        shape.BoundingRadii = [new Vector4(0.5f, 0.5f, 0, 1)];
        model.Materials.Add("other", new BfresSharp.Model.Material.Material { Name = "other" });
        return BfresFile.Write(file);
    }

    private static Shape Stored(byte[] bytes, string name) => BfresFile.Read(bytes).Models.Values[0].Shapes.Values.Single(s => s.Name == name);

    [Fact]
    public void ItReadsAsItsTrianglesWhereItsBoneStands()
    {
        ShapeData shape = Assert.Single(BfresImporter.Read(Model(), "m.bfres").Models[0].Shapes);
        Assert.Equal([5f, 0, 0, 6, 0, 0, 5, 1, 0], shape.Positions);
        Assert.Equal<uint>([0, 1, 2], shape.Indices);
        Assert.Equal(["_p0"], shape.VertexAttributes!);
        Assert.Equal(new Vector3(6, 1, 0), shape.Max);
        Assert.Null(shape.Levels);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void WhatComesBackFromGltfIsTheFilesOwnUnlessItMoved(float lift)
    {
        ModelDocument document = BfresImporter.Read(Model(), "m.bfres");
        byte[] before = document.Editor!.Write();
        ModelData model = document.Models[0];
        ImportedModel exported = ModelSources.Exported(document, 0), back = GltfModelTests.RoundTrip(document);
        ImportedMesh mesh = Assert.Single(back.Meshes);
        for (int i = 0; i < mesh.Positions.Length; i++) mesh.Positions[i].Y += lift;
        Batch edit = ModelImport.ToReplaceObjectsEdit(model, 0, back, [0], [0], true, 0, ImportMatch.Of(model, exported, back));
        if (edit.Edits.Count > 0) document.Editor.Apply(document, edit);
        byte[] saved = document.Editor.Write();
        if (lift == 0f)
        {
            Assert.Equal(before, saved);
            return;
        }

        // A moved object is saved as an ordinary one.
        Shape made = Stored(saved, "tri_shape");
        Assert.Null(made.Cluster);
        Assert.Equal(2u, made.Flags);
        Assert.Equal(lift + 1, BfresImporter.Read(saved, "m.bfres").Models[0].Shapes[0].Max.Y, 4);
    }

    [Fact]
    public void AnObjectAddedBesideItIsAnOrdinaryOne()
    {
        ModelDocument document = BfresImporter.Read(Model(), "m.bfres");
        NewShape added = new("Added", 0, [0, 0, 0, 1, 0, 0, 0, 1, 0], [0, 0, 1, 0, 0, 1, 0, 0, 1], [], [0, 1, 2]);
        document.Editor!.Apply(document, new AddShapes(0, [added], 0));
        byte[] saved = document.Editor.Write();
        Assert.Equal(2u, Stored(saved, "Added").Flags);
        Assert.Single(Stored(saved, "Added").Meshes);
        Assert.Equal(Block().Data, Stored(saved, "tri_shape").Cluster!.Data);
    }

    [Fact]
    public void ItTakesOnlyAMaterialThatNeedsNothingAdded()
    {
        ModelDocument document = BfresImporter.Read(Model(), "m.bfres");
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        InvalidOperationException lacking = Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new SetShapeMaterial(0, 0, 1, -1, ["_p0", "_c0"])));
        Assert.Contains("clustered object", lacking.Message);
        Assert.Contains("_c0", lacking.Message);
        Assert.Contains("cannot be skinned", Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new SetShapeMaterial(0, 0, 1, 4, []))).Message);
        Assert.Equal(before, editor.Write());
        editor.Apply(document, new SetShapeMaterial(0, 0, 1, -1, ["_p0"]));
        Assert.Equal(1, Stored(editor.Write(), "tri_shape").MaterialIndex);
    }

    // Clustered objects of the Switch 2 game go out as glTF and come back over themselves. Needs BFRESSTUDIO_OOT_ROMFS.
    [Theory]
    [InlineData("Obj_BrokenBox_A.Obj_BrokenBox_A_04")]
    [InlineData("Land_SpiritTemple_ModuleWall_D.Land_SpiritTemple_ModuleWall_D_02")]
    [InlineData("Land_Kokiri_FieldProp_A.Land_Kokiri_FieldProp_Fence_A_03")]
    public void AGameModelWithClustersImportedAsItIsLeavesItsFileAsItWas(string name)
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_OOT_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        ModelDocument document = BfresImporter.Load(Path.Combine(romfs, "Model", name + ".bfres.zs"), [romfs]);
        byte[] before = document.Editor!.Write();
        ModelData model = document.Models[0];
        Assert.All(model.Shapes, shape => Assert.NotEmpty(shape.Indices));
        ImportedModel back = GltfModelTests.RoundTrip(document);
        ImportMatch match = ImportMatch.Of(model, ModelSources.Exported(document, 0), back);
        int[] meshes = [.. Enumerable.Range(0, back.Meshes.Count)];
        Batch edit = ModelImport.ToReplaceObjectsEdit(model, 0, back, meshes, ModelImport.GuessMaterials(model, back), back.Bones.Count > 0, 0, match);
        if (edit.Edits.Count > 0) document.Editor.Apply(document, edit);
        Assert.Equal(before, document.Editor.Write());
    }
}
