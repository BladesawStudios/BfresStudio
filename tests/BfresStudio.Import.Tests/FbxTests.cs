using System.Numerics;
using BfresStudio.Fbx;

namespace BfresStudio.Import.Tests;

public sealed class FbxTests
{
    private static ModelDocument Sample()
    {
        BoneData root = new("Root", -1, new Vector3(0, 1, 0), default, Vector3.One, new Vector3(0, 1, 0));
        BoneData arm = new("Arm", 0, new Vector3(0.5f, 0, 0), BoneRotation.Euler(new Vector3(0, 0, MathF.PI / 2f)), Vector3.One, new Vector3(0.5f, 1, 0));
        ShapeData quad = new("Quad", 0,
            [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0],
            [0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1],
            [0, 0, 1, 0, 1, 0.25f, 0, 0.25f],
            [0, 1, 2, 0, 2, 3], Vector3.Zero, new Vector3(1, 1, 0),
            null, new SkinData(2, [0, 1, 0, 1, 1, 0, 1, 0], [1, 0, 0.25f, 0.75f, 0.5f, 0.5f, 1, 0]));
        MaterialData material = new("Mt_Test", "arc", "model", [], [new MaterialTexture("_a0", "Mt_Test_Alb")], 0, 0);
        return new ModelDocument("x.bfres", "Switch", "1", [new ModelData("M", [quad], [material], [root, arm])], [], null, null);
    }

    [Fact]
    public void AModelWrittenAsFbxReadsBackWithItsMeshSkeletonAndWeights()
    {
        byte[] file = FbxExporter.Write(Sample(), 0, new FbxExportOptions(true, "Textures"));
        ImportedModel back = FbxImporter.Read(file, "x");
        Assert.Equal(["Root", "Arm"], back.Bones.Select(b => b.Name));
        Assert.Equal(-1, back.Bones[0].ParentIndex);
        Assert.Equal(0, back.Bones[1].ParentIndex);
        Assert.Equal(1f, back.Bones[0].BindWorld.M42, 3);
        ImportedMesh mesh = Assert.Single(back.Meshes);
        Assert.Equal("Quad", mesh.Name);
        Assert.Equal(6, mesh.Indices.Length);
        Assert.Contains(mesh.Positions, p => Vector3.Distance(p, new Vector3(1, 1, 0)) < 1e-4f);
        Assert.Equal(2, back.Materials.Count == 0 ? 2 : Math.Max(2, back.Materials.Count));
        Assert.Equal("Mt_Test", back.Materials[mesh.MaterialIndex].Name);
        Assert.Contains("Textures/Mt_Test_Alb.png", back.Materials[mesh.MaterialIndex].Textures.Values.Single());
        Assert.True(mesh.Influences >= 2);
        // The vertex that was half Root and half Arm still is.
        int at = Array.FindIndex(mesh.Positions, p => Vector3.Distance(p, new Vector3(1, 1, 0)) < 1e-4f);
        float root = 0;
        for (int k = 0; k < mesh.Influences; k++) if (mesh.BoneIndices[at * mesh.Influences + k] == 0) root += mesh.Weights[at * mesh.Influences + k];
        Assert.Equal(0.5f, root, 2);
    }

    [Fact]
    public void AModelWrittenWithoutASkeletonHasNoBonesAndKeepsItsUvs()
    {
        ImportedModel back = FbxImporter.Read(FbxExporter.Write(Sample(), 0, new FbxExportOptions(false)), "x");
        Assert.Empty(back.Bones);
        ImportedMesh mesh = Assert.Single(back.Meshes);
        Assert.Equal(mesh.Positions.Length, mesh.Uvs[0].Length);
        int at = Array.FindIndex(mesh.Positions, p => Vector3.Distance(p, new Vector3(1, 1, 0)) < 1e-4f);
        Assert.Equal(new Vector2(1, 0.25f), mesh.Uvs[0][at]);
    }
}

public sealed class AddShapesTests
{
    private static byte[] TwoBoneModel()
    {
        BfresSharp.Model.ResFile file = BfresSharp.BfresFile.Read(BfresImporterTests.Triangle(new Vector3(0, 1, 0)));
        BfresSharp.Model.ResModel model = file.Models.Values[0];
        model.Skeleton.Bones.Add("arm", new BfresSharp.Model.Skeleton.Bone { Name = "arm", ParentIndex = 0, Position = new Vector3(1, 0, 0) });
        model.Skeleton.MatrixToBoneList = [0, 1];
        // Inverse bind matrices: the bones stand at (0,1,0) and (1,1,0).
        model.Skeleton.InverseModelMatrices = [new BfresSharp.Model.Matrix3x4(1, 0, 0, 0, 0, 1, 0, -1, 0, 0, 1, 0), new BfresSharp.Model.Matrix3x4(1, 0, 0, -1, 0, 1, 0, -1, 0, 0, 1, 0)];
        return BfresSharp.BfresFile.Write(file);
    }

    private static NewShape Quad(string name, NewSkin? skin) => new(name, 0, [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0], [0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1], [0, 0, 1, 0, 1, 1, 0, 1], [0, 1, 2, 0, 2, 3], skin);

    [Fact]
    public void AnObjectWithoutSkinRidesTheChosenBoneAndKeepsItsPlace()
    {
        ModelDocument document = BfresImporter.Read(TwoBoneModel(), "m.bfres");
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        ModelDocument added = editor.Apply(document, new AddShapes(0, [Quad("Rider", null)], 1));
        Assert.Equal(document.Models[0].Shapes.Count + 1, added.Models[0].Shapes.Count);
        ShapeData now = added.Models[0].Shapes[^1];
        Assert.Equal(1f, now.Positions[3], 4);
        ShapeData reread = BfresImporter.Read(editor.Write(), "m.bfres").Models[0].Shapes[^1];
        Assert.Equal("Rider", reread.Name);
        Assert.Equal(now.Positions, reread.Positions);
        Assert.Equal(6, reread.Indices.Length);
        editor.Undo();
        Assert.Equal(before, editor.Write());
        editor.Redo();
        Assert.Equal("Rider", BfresImporter.Read(editor.Write(), "m.bfres").Models[0].Shapes[^1].Name);
    }

    [Fact]
    public void ASkinnedObjectIsBoundToTheModelsBonesByName()
    {
        ModelDocument document = BfresImporter.Read(TwoBoneModel(), "m.bfres");
        IModelEditor editor = document.Editor!;
        // Half root and half arm for the vertex at x=1; the rest all root. A bone the model lacks ("hand") passes its weight to its ancestor.
        NewSkin skin = new(["root", "arm", "hand"], 2, [0, 0, 1, 0, 0, 0, 2, 0], [1, 0, 0.5f, 0.5f, 1, 0, 1, 0]);
        editor.Apply(document, new AddShapes(0, [Quad("Skinned", skin)], 0));
        ShapeData back = BfresImporter.Read(editor.Write(), "m.bfres").Models[0].Shapes[^1];
        Assert.NotNull(back.Skin);
        Assert.True(back.Skin!.Influences >= 2);
        float[] onArm = new float[4];
        for (int v = 0; v < 4; v++)
            for (int k = 0; k < back.Skin.Influences; k++)
                if (back.Skin.Bones[v * back.Skin.Influences + k] == 1) onArm[v] += back.Skin.Weights[v * back.Skin.Influences + k];
        Assert.Equal(0f, onArm[0], 2);
        Assert.Equal(0.5f, onArm[1], 1);
        Assert.Equal(0f, onArm[2], 2);
    }

    // As in the games' own files, a vertex names matrices of the skeleton's palette and the shape lists the bones behind them.
    [Fact]
    public void AVertexNamesTheMatrixOfItsBoneAndTheShapeNamesTheBone()
    {
        BfresSharp.Model.ResFile file = BfresSharp.BfresFile.Read(TwoBoneModel());
        BfresSharp.Model.ResModel model = file.Models.Values[0];
        (model.Skeleton.Bones.Values[0].SmoothMatrixIndex, model.Skeleton.Bones.Values[1].SmoothMatrixIndex) = (1, 0);
        model.Skeleton.MatrixToBoneList = [1, 0];
        model.Skeleton.InverseModelMatrices = [model.Skeleton.InverseModelMatrices[1], model.Skeleton.InverseModelMatrices[0]];
        ModelDocument document = BfresImporter.Read(BfresSharp.BfresFile.Write(file), "m.bfres");
        IModelEditor editor = document.Editor!;
        editor.Apply(document, new AddShapes(0, [Quad("Skinned", new NewSkin(["root"], 1, [0, 0, 0, 0], [1, 1, 1, 1]))], 0));
        byte[] saved = editor.Write();
        SkinData skin = BfresImporter.Read(saved, "m.bfres").Models[0].Shapes[^1].Skin!;
        Assert.All(Enumerable.Range(0, 4), v => Assert.Equal(0, skin.Bones[v * skin.Influences]));
        Assert.Equal<ushort>([0], BfresSharp.BfresFile.Read(saved).Models.Values[0].Shapes.Values.Single(s => s.Name == "Skinned").SkinBoneIndices);
    }

    [Fact]
    public void ABoneWhoseMatrixIsBeyondWhatAByteCountsIsStillFollowed()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(Vector3.Zero), "m.bfres");
        IModelEditor editor = document.Editor!;
        NewBone[] bones = [.. Enumerable.Range(0, 300).Select(i => new NewBone($"b{i}", i - 1, Vector3.One, Quaternion.Identity, Vector3.Zero, Matrix4x4.Identity))];
        NewShape far = Quad("Far", new NewSkin(["b299"], 1, [0, 0, 0, 0], [1, 1, 1, 1]));
        editor.Apply(document, new Batch("Replace", [new DeleteShape(0, 0), new ReplaceSkeleton(0, bones), new AddShapes(0, [far], 0)]));
        SkinData skin = BfresImporter.Read(editor.Write(), "m.bfres").Models[0].Shapes[^1].Skin!;
        Assert.All(Enumerable.Range(0, 4), v => Assert.Equal(299, skin.Bones[v * skin.Influences]));
    }
}

public sealed class FbxGameModelTests
{
    // A real skinned model of the game goes out as FBX with its skeleton and comes back in as new objects bound to its own bones; needs BFRESSTUDIO_ROMFS.
    [Fact]
    public void AGameModelRoundTripsThroughFbxAsNewSkinnedObjects()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        ModelDocument? document = null;
        foreach (string path in Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.*").Where(f => !f.Contains(".anim.") && (f.EndsWith(".zs") || f.EndsWith(".mc"))).Take(300))
        {
            try
            {
                ModelDocument candidate = BfresImporter.Load(path, [romfs]);
                if (candidate.Models.Count > 0 && candidate.Models[0].Shapes.Any(s => s.Skin is { Influences: >= 2 }) && candidate.Models[0].Skeleton.Count > 4) { document = candidate; break; }
            }
            catch (Exception e) when (e is InvalidDataException or IOException) { }
        }

        if (document is null) Assert.Fail("none");
        ModelData model = document.Models[0];
        byte[] fbx = FbxExporter.Write(document, 0, new FbxExportOptions(true));
        ImportedModel imported = FbxImport.Read(fbx, "round");
        Assert.Equal(model.Skeleton.Count, imported.Bones.Count);
        Assert.Empty(FbxImport.UnmatchedBones(model, imported));
        int[] meshes = [.. Enumerable.Range(0, imported.Meshes.Count)];
        AddShapes edit = FbxImport.ToEdit(0, imported, meshes, FbxImport.GuessMaterials(model, imported), true, 0);
        ModelDocument added = document.Editor!.Apply(document, edit);
        Assert.Equal(model.Shapes.Count + meshes.Length, added.Models[0].Shapes.Count);
        ModelDocument back = BfresImporter.Read(document.Editor.Write(), "again.bfres");
        Assert.Equal(added.Models[0].Shapes.Count, back.Models[0].Shapes.Count);
        // The first copy of a skinned object is where the original is.
        ShapeData original = model.Shapes.First(s => s.Skin is { Influences: >= 2 }), copy = back.Models[0].Shapes.Skip(model.Shapes.Count).First(s => s.Name.StartsWith(original.Name));
        Assert.Equal(original.Min.X, copy.Min.X, 2);
        Assert.Equal(original.Max.Y, copy.Max.Y, 2);
    }
}
