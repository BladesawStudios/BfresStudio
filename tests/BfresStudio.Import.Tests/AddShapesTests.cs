using System.Numerics;

namespace BfresStudio.Import.Tests;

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
