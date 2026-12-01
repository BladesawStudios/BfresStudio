using BfresSharp;
using BfresSharp.Model;
using BfresSharp.Model.Material;

namespace BfresStudio.Import.Tests;

public sealed class EditingTests
{
    private static ModelDocument Quad() => BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");

    // Another model's material, to copy from: it has a normal map of its own and an albedo sampler written without the underscore.
    private static byte[] Source()
    {
        ResFile file = BfresFile.Read(BfresImporterTests.TexturedQuad());
        Material material = new() { Name = "other", TextureRefs = ["other_normal", "other_albedo"] };
        material.Samplers.Add("_n0", new Sampler());
        material.Samplers.Add("a0", new Sampler());
        file.Models.Values[0].Materials.Add("other", material);
        return BfresFile.Write(file);
    }

    [Fact]
    public void AReplacedMaterialKeepsItsNameAndTexturesAndUndoRestoresTheFileBytes()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres", readExample: _ => Source());
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        ModelDocument replaced = editor.Apply(document, new ReplaceMaterialWith(0, 0, "o.bfres", "other", ["_p0", "_t0"]));
        MaterialTexture[] ported = [new("_n0", "other_normal"), new("a0", "checker")];
        MaterialData material = Assert.Single(replaced.Models[0].Materials);
        Assert.Equal("mat", material.Name);
        Assert.Equal(ported, material.Textures);
        Assert.Contains("_t0", replaced.Models[0].Shapes[0].Attributes);
        Assert.False(PreparedCoverage.Of(document).Covers(PreparedCoverage.Of(replaced)));
        ModelDocument reread = BfresImporter.Read(editor.Write(), "q.bfres");
        Assert.Equal("mat", reread.Models[0].Materials[0].Name);
        Assert.Equal(ported, reread.Models[0].Materials[0].Textures);
        Assert.Contains("_t0", reread.Models[0].Shapes[0].Attributes);
        byte[] after = editor.Write();
        Assert.Equal(document, editor.Undo());
        Assert.Equal(before, editor.Write());
        editor.Redo();
        Assert.Equal(after, editor.Write());
    }

    [Fact]
    public void AReplacementThatCannotBeReadChangesNothing()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres", readExample: _ => Source());
        byte[] before = document.Editor!.Write();
        Assert.Throws<InvalidOperationException>(() => document.Editor!.Apply(document, new ReplaceMaterialWith(0, 0, "o.bfres", "missing")));
        Assert.Throws<InvalidOperationException>(() => document.Editor!.Apply(document, new ReplaceMaterialWith(0, 3, "o.bfres", "other")));
        Assert.Equal(before, document.Editor!.Write());
        Assert.False(document.Editor!.Dirty);
    }

    [Fact]
    public void HidingAMaterialAndABoneShowsInTheDocumentAndUndoesAndRedoes()
    {
        ModelDocument document = Quad();
        Assert.True(document.Models[0].Materials[0].Visible);
        IModelEditor editor = document.Editor!;
        ModelDocument hidden = editor.Apply(document, new SetBoneVisible(0, 0, false));
        hidden = editor.Apply(hidden, new SetMaterialVisible(0, 0, false));
        Assert.False(hidden.Models[0].Materials[0].Visible);
        Assert.False(hidden.Models[0].Skeleton[0].Visible);
        Assert.Equal("Hide Material", editor.UndoLabel);
        ModelDocument undone = editor.Undo();
        Assert.True(undone.Models[0].Materials[0].Visible);
        Assert.Equal("Show Material", ((ModelEdit)new SetMaterialVisible(0, 0, true)).Label);
        Assert.False(editor.Redo().Models[0].Materials[0].Visible);
    }

    [Fact]
    public void ARenameChangesTheNameAndAnEmptyOrTakenNameIsRefused()
    {
        ModelDocument document = Quad();
        IModelEditor editor = document.Editor!;
        ModelDocument renamed = editor.Apply(document, new RenameMaterial(0, 0, "Mt_Better"));
        Assert.Equal("Mt_Better", renamed.Models[0].Materials[0].Name);
        Assert.Throws<InvalidOperationException>(() => editor.Apply(renamed, new RenameMaterial(0, 0, "  ")));
        Assert.Throws<InvalidOperationException>(() => editor.Apply(renamed, new RenameBone(0, 0, "root")));
        Assert.Equal("Rename Material", editor.UndoLabel);
        Assert.Equal("mat", editor.Undo().Models[0].Materials[0].Name);
    }

    [Fact]
    public void ADeletedShapeIsGoneUntilUndoAndIsRecordedAsRemoved()
    {
        ModelDocument document = Quad();
        IModelEditor editor = document.Editor!;
        ModelDocument deleted = editor.Apply(document, new DeleteShape(0, 0));
        Assert.Empty(deleted.Models[0].Shapes);
        Assert.Contains(0, editor.RemovedShapes(0));
        Assert.Single(editor.Undo().Models[0].Shapes);
        Assert.Empty(editor.RemovedShapes(0));
    }

    [Fact]
    public void AUsedMaterialCannotBeDeletedButAnUnusedOneCanAndUndoRestoresTheFileBytes()
    {
        ModelDocument document = Quad();
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new DeleteMaterial(0, 0)));
        ModelDocument emptied = editor.Apply(document, new DeleteShape(0, 0));
        emptied = editor.Apply(emptied, new DeleteMaterial(0, 0));
        Assert.Empty(emptied.Models[0].Materials);
        ModelDocument reread = BfresImporter.Read(editor.Write(), "q.bfres");
        Assert.Empty(reread.Models[0].Shapes);
        Assert.Empty(reread.Models[0].Materials);
        editor.Undo();
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    [Fact]
    public void ABoneWithAShapeOnItCannotBeDeletedButAFreeOneCanAndUndoRestoresTheFileBytes()
    {
        ModelDocument document = Quad();
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new DeleteBone(0, 0)));
        ModelDocument emptied = editor.Apply(document, new DeleteShape(0, 0));
        emptied = editor.Apply(emptied, new DeleteBone(0, 0));
        Assert.Empty(emptied.Models[0].Skeleton);
        editor.Undo();
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    [Fact]
    public void ABatchUndoesAsOneAndARefusedPartTakesBackTheRest()
    {
        ModelDocument document = Quad();
        IModelEditor editor = document.Editor!;
        ModelDocument both = editor.Apply(document, new Batch("Both", [new SetMaterialVisible(0, 0, false), new RenameBone(0, 0, "hips")]));
        Assert.Equal("hips", both.Models[0].Skeleton[0].Name);
        Assert.Equal("Both", editor.UndoLabel);
        ModelDocument back = editor.Undo();
        Assert.True(back.Models[0].Materials[0].Visible);
        Assert.Equal("root", back.Models[0].Skeleton[0].Name);

        Assert.Throws<InvalidOperationException>(() => editor.Apply(back, new Batch("Bad", [new SetMaterialVisible(0, 0, false), new RenameBone(0, 0, "")])));
        ModelDocument check = editor.Apply(back, new SetMaterialVisible(0, 0, false));
        Assert.False(check.Models[0].Materials[0].Visible);
        editor.Undo();
        Assert.Equal("Hide Material", editor.RedoLabel);
    }

    [Fact]
    public void DirtyFollowsTheUndoStackAndSavingMakesItClean()
    {
        ModelDocument document = Quad();
        IModelEditor editor = document.Editor!;
        Assert.False(editor.Dirty);
        ModelDocument edited = editor.Apply(document, new SetMaterialVisible(0, 0, false));
        Assert.True(editor.Dirty);
        editor.MarkSaved();
        Assert.False(editor.Dirty);
        editor.Undo();
        Assert.True(editor.Dirty);
        editor.Redo();
        Assert.False(editor.Dirty);
        editor.Undo();
        editor.Apply(document, new SetMaterialVisible(0, 0, false));
        Assert.True(editor.Dirty);
        Assert.NotNull(edited);
    }

    // A Breath of the Wild model (.sbfres) is Yaz0 packed on disk, so saving packs it again and opening it unpacks it.
    [Fact]
    public void ASavedSbfresIsYaz0PackedAndOpensAgain()
    {
        string folder = Path.Combine(Path.GetTempPath(), "bfres-sbfres-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "q.sbfres");
            File.WriteAllBytes(path, BfresImporterTests.TexturedQuad());
            ModelDocument document = BfresImporter.Read(File.ReadAllBytes(path), path);
            document = document.Editor!.Apply(document, new RenameMaterial(0, 0, "Mt_Saved"));
            ModelSaver.Save(document, path, []);
            Assert.True(Yaz0Sharp.Yaz0.IsCompressed(File.ReadAllBytes(path)));
            Assert.Equal("Mt_Saved", BfresImporter.Load(path, []).Models[0].Materials[0].Name);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void ASavedFileReadsBackAsEditedAndTheFirstOverwriteKeepsABackup()
    {
        string folder = Path.Combine(Path.GetTempPath(), "bfres-edit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "q.bfres");
            byte[] original = BfresImporterTests.TexturedQuad();
            File.WriteAllBytes(path, original);
            ModelDocument document = BfresImporter.Load(path, []);
            IModelEditor editor = document.Editor!;
            document = editor.Apply(document, new SetMaterialVisible(0, 0, false));
            document = editor.Apply(document, new RenameMaterial(0, 0, "Mt_Edited"));
            ModelSaver.Save(document, path, []);

            ModelDocument read = BfresImporter.Read(File.ReadAllBytes(path), path);
            Assert.False(read.Models[0].Materials[0].Visible);
            Assert.Equal("Mt_Edited", read.Models[0].Materials[0].Name);
            Assert.Equal(original, File.ReadAllBytes(path + ".bak"));

            document = editor.Apply(document, new SetBoneVisible(0, 0, false));
            ModelSaver.Save(document, path, []);
            Assert.Equal(original, File.ReadAllBytes(path + ".bak"));
            Assert.False(BfresImporter.Read(File.ReadAllBytes(path), path).Models[0].Skeleton[0].Visible);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void TheStateReadsHiddenMaterialsFromTheFileAndGuardsUnsavedChanges()
    {
        StudioState state = new();
        state.Open(Quad());
        Assert.Empty(state.Visibility.HiddenMaterials);
        state.Visibility.SetMaterialHidden(0, 0, true);
        Assert.True(state.Visibility.IsHidden(0, 0));
        Assert.True(state.Dirty);
        bool ran = false;
        state.Unsaved.Guard(() => ran = true);
        Assert.False(ran);
        state.Unsaved.Answer(UnsavedAnswer.Cancel);
        Assert.False(ran);
        state.Unsaved.Guard(() => ran = true);
        state.Unsaved.Answer(UnsavedAnswer.Discard);
        Assert.True(ran);
        Assert.True(state.Dirty);
        state.Undo();
        Assert.False(state.Visibility.IsHidden(0, 0));
    }

    [Fact]
    public void AFileWithoutChangesIsNotAskedAbout()
    {
        StudioState state = new();
        state.Open(Quad());
        int ran = 0;
        state.Unsaved.Guard(() => ran++);
        // Hiding in the view changes nothing in the file, a refused edit changes nothing, and an edit that is undone leaves nothing.
        state.Visibility.SetShapesHidden([new ShapeSelection(0, 0)], true);
        state.Edit(new RenameShape(0, 0, state.Document!.Models[0].Shapes[0].Name));
        state.Unsaved.Guard(() => ran++);
        state.Visibility.SetMaterialHidden(0, 0, true);
        state.Undo();
        state.Unsaved.Guard(() => ran++);
        Assert.Equal(3, ran);
        Assert.Null(state.Unsaved.Pending);
    }

    [Fact]
    public void NothingIsEditedWhileAnotherFileIsOpening()
    {
        StudioState state = new();
        state.Open(Quad());
        state.Visibility.SetMaterialHidden(0, 0, true);
        state.Opening = "next.bfres";
        state.Undo();
        state.Edit(new DeleteShape(0, 0));
        Assert.True(state.Visibility.IsHidden(0, 0));
        Assert.Single(state.Document!.Models[0].Shapes);
        Assert.Contains("next.bfres", state.Message);
        state.Opening = null;
        state.Undo();
        Assert.False(state.Visibility.IsHidden(0, 0));
    }

    [Fact]
    public void DeletingTheSelectedShapeClearsTheSelection()
    {
        StudioState state = new();
        state.Open(Quad());
        state.Selection.SelectShape(new ShapeSelection(0, 0));
        bool shapes = false;
        state.DocumentEdited += changed => shapes = changed;
        state.Edit(new DeleteShape(0, 0));
        Assert.True(shapes);
        Assert.Empty(state.Selection.Shapes);
        Assert.Null(state.Selection.Shape);
    }

    [Fact]
    public void SavingAnswerRunsTheWaitingActionOnlyAfterTheWrite()
    {
        StudioState state = new();
        state.Open(Quad());
        state.Visibility.SetMaterialHidden(0, 0, true);
        bool ran = false, asked = false;
        state.SaveRequested += () => asked = true;
        state.Unsaved.Guard(() => ran = true);
        state.Unsaved.Answer(UnsavedAnswer.Save);
        Assert.True(asked);
        Assert.False(ran);
        state.Unsaved.Saved(false);
        Assert.False(ran);
        state.Unsaved.Guard(() => ran = true);
        state.Unsaved.Answer(UnsavedAnswer.Save);
        state.Unsaved.Saved(true);
        Assert.True(ran);
        Assert.False(state.Dirty);
    }

    // A path inside a game dump (a folder with Pack/ZsDic.pack.zs) is never written.
    [Fact]
    public void AGameDumpIsNeverWritten()
    {
        string root = Path.Combine(Path.GetTempPath(), "dump-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "Pack"));
        Directory.CreateDirectory(Path.Combine(root, "Model"));
        File.WriteAllBytes(Path.Combine(root, "Pack", "ZsDic.pack.zs"), [0]);
        try
        {
            ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(default), "t.bfres");
            string path = Path.Combine(root, "Model", "t.bfres");
            Assert.True(GameFolders.IsVanilla(path));
            Assert.Throws<InvalidOperationException>(() => ModelSaver.Save(document, path, []));
            Assert.False(File.Exists(path));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
