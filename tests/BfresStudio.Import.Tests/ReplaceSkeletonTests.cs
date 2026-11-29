using System.Numerics;
using BfresStudio.Fbx;

namespace BfresStudio.Import.Tests;

public sealed class ReplaceSkeletonTests
{
    [Fact]
    public void AnFbxCanReplaceAModelsSkeletonAndObjectsAndUndoBringsThemBack()
    {
        ShapeData quad = new("Quad", 0, [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0], [0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1], [0, 0, 1, 0, 1, 1, 0, 1], [0, 1, 2, 0, 2, 3], Vector3.Zero, Vector3.One, null,
            new SkinData(2, [0, 1, 0, 1, 2, 0, 2, 0], [1, 0, 0.5f, 0.5f, 1, 0, 1, 0]));
        BoneData[] bones =
        [
            new("Hips", -1, new Vector3(0, 1, 0), default, Vector3.One, new Vector3(0, 1, 0)),
            new("Spine", 0, new Vector3(0, 0.5f, 0), default, Vector3.One, new Vector3(0, 1.5f, 0)),
            new("Head", 1, new Vector3(0, 0.5f, 0), BoneRotation.Euler(new Vector3(10, 20, 30) * (MathF.PI / 180f)), Vector3.One, new Vector3(0, 2, 0)),
        ];
        ModelDocument source = new("x.bfres", "Switch", "1", [new ModelData("M", [quad], [new MaterialData("Mt", "a", "m", [], [], 0, 0)], bones)], [], null, null);
        ImportedModel fbx = FbxImport.Read(FbxExporter.Write(source, 0), "x");

        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(Vector3.Zero), "m.bfres");
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        ModelEdit edit = FbxImport.ToReplaceEdit(document.Models[0], 0, fbx, [0], [0]);
        ModelDocument replaced = editor.Apply(document, edit);
        Assert.Equal(["Hips", "Spine", "Head"], replaced.Models[0].Skeleton.Select(b => b.Name));
        Assert.Equal(["Quad"], replaced.Models[0].Shapes.Select(s => s.Name));
        ModelDocument back = BfresImporter.Read(editor.Write(), "m.bfres");
        Assert.Equal(1.5f, back.Models[0].Skeleton[1].Head.Y, 3);
        Assert.Equal(2f, back.Models[0].Skeleton[2].Head.Y, 3);
        Assert.Equal(1f, back.Models[0].Shapes[0].Max.X, 3);
        Assert.NotNull(back.Models[0].Shapes[0].Skin);
        editor.Undo();
        Assert.Equal(before, editor.Write());
        editor.Redo();
        Assert.Equal(3, BfresImporter.Read(editor.Write(), "m.bfres").Models[0].Skeleton.Count);
    }

    [Fact]
    public void ReplacingObjectsKeepsTheSkeletonAndGivesTheNewShapesATangent()
    {
        ShapeData quad = new("Quad", 0, [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0], [0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1], [0, 0, 1, 0, 1, 1, 0, 1], [0, 1, 2, 0, 2, 3], Vector3.Zero, Vector3.One);
        ModelDocument source = new("x.bfres", "Switch", "1", [new ModelData("M", [quad], [new MaterialData("Mt", "a", "m", [], [], 0, 0)], [new BoneData("Root", -1, Vector3.Zero, default, Vector3.One, Vector3.Zero)])], [], null, null);
        ImportedModel fbx = FbxImport.Read(FbxExporter.Write(source, 0), "x");
        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(Vector3.Zero), "m.bfres");
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        int bones = document.Models[0].Skeleton.Count;
        ModelDocument replaced = editor.Apply(document, FbxImport.ToReplaceObjectsEdit(document.Models[0], 0, fbx, [0], [0], false, 0));
        Assert.Equal(["Quad"], replaced.Models[0].Shapes.Select(s => s.Name));
        Assert.Equal(bones, replaced.Models[0].Skeleton.Count);
        Assert.Contains("_t0", BfresImporter.Read(editor.Write(), "m.bfres").Models[0].Shapes[0].Attributes);
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    [Fact]
    public void EulerAnglesRebuildTheRotationTheyCameFrom()
    {
        Matrix4x4 m = Matrix4x4.CreateRotationX(0.3f) * Matrix4x4.CreateRotationY(-0.7f) * Matrix4x4.CreateRotationZ(1.1f);
        Vector3 e = BfresEditor.EulerXyz(m);
        Matrix4x4 again = Matrix4x4.CreateRotationX(e.X) * Matrix4x4.CreateRotationY(e.Y) * Matrix4x4.CreateRotationZ(e.Z);
        Assert.Equal(m.M11, again.M11, 4);
        Assert.Equal(m.M23, again.M23, 4);
        Assert.Equal(m.M32, again.M32, 4);
    }

    // The stored inverse bind matrices of real models are what this makes from the bones' world poses; needs BFRESSTUDIO_ROMFS.
    [Fact]
    public void InverseMatricesMatchTheOnesRealModelsStore()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        int checkedOnes = 0;
        foreach (string path in Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.*").Where(f => !f.Contains(".anim.") && (f.EndsWith(".zs") || f.EndsWith(".mc"))).Take(200))
        {
            BfresSharp.Model.ResFile file;
            try { file = BfresSharp.BfresFile.Read(ModelFiles.ReadBytes(path, [romfs])); }
            catch (Exception e) when (e is InvalidDataException or IOException) { continue; }
            foreach (BfresSharp.Model.ResModel model in file.Models.Values)
            {
                var skeleton = model.Skeleton;
                if (skeleton.InverseModelMatrices.Count == 0 || skeleton.Bones.Count == 0) continue;
                Matrix4x4[] world = BfresImporter.WorldMatrices(skeleton);
                for (int k = 0; k < skeleton.InverseModelMatrices.Count && k < skeleton.MatrixToBoneList.Count; k++)
                {
                    float[] stored = skeleton.InverseModelMatrices[k].ToArray(), mine = BfresEditor.InverseOf(world[skeleton.MatrixToBoneList[k]]).ToArray();
                    for (int c = 0; c < 12; c++) Assert.InRange(MathF.Abs(stored[c] - mine[c]), 0f, 0.02f);
                    checkedOnes++;
                }
            }
        }

        Assert.True(checkedOnes > 0);
    }
}
