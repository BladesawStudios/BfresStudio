using BfresSharp;
using BfresSharp.Model;
using BfresSharp.Model.Material;

namespace BfresStudio.Import.Tests;

public sealed class EditingTests
{
    private static ModelDocument Quad() => BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");

    // Its albedo sampler is written without the underscore.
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
    public void ACopiedMaterialListsTheTexturesItNamesAsReopeningWould()
    {
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "other_albedo", 16, 16, new PictureTraits(false, false, false));
        byte[] bntx = TextureExport.Bntx("other_albedo", plan, new byte[16 * 16 * 4], 16, 16);
        List<string> asked = [];
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres", readExample: _ => Source(), findTextures: (path, copiedFrom, wanted) =>
        {
            asked.AddRange(wanted.Order().Prepend(copiedFrom).Prepend(path));
            (List<TextureInfo> infos, List<TextureImage> images) = TextureLoader.Load(new ResFile(), wanted, name => name == "other_albedo" ? bntx : null);
            return new FoundTextures(infos, images, []);
        });
        IModelEditor editor = document.Editor!;
        ModelDocument added = editor.Apply(document with { Path = "mod/q.bfres" }, new AddMaterial(0, "o.bfres", "other", "Mt_Added"));
        Assert.Equal(["mod/q.bfres", "o.bfres", "other_albedo", "other_normal"], asked);
        TextureInfo found = added.Textures.Single(t => t.Name == "other_albedo");
        Assert.True(found.Shared);
        Assert.Null(found.Source);
        Assert.Contains(added.Images!, i => i.Name == "other_albedo");
        Assert.DoesNotContain(added.Textures, t => t.Name == "other_normal");
        Assert.DoesNotContain(editor.Undo().Textures, t => t.Name == "other_albedo");

        // Its own slots keep their textures, so a replacement asks only for what is new to the file.
        asked.Clear();
        ModelDocument replaced = editor.Apply(document, new ReplaceMaterialWith(0, 0, "o.bfres", "other", ["_p0", "_t0"]));
        Assert.Equal(replaced.Models[0].Materials[0].Textures.Select(t => t.Texture).Except(document.Textures.Select(t => t.Name)).Order().Prepend("o.bfres").Prepend("q.bfres"), asked);
    }

    [Fact]
    public void TexturesOnlyTheModelCopiedFromHasAreBroughtAlongForTheTextureFile()
    {
        TexturePlan plan = TextureRules.Plan(TextureGame.Botw, "other_albedo", 16, 16, new PictureTraits(false, false, false));
        byte[] bntx = TextureExport.Bntx("other_albedo", plan, new byte[16 * 16 * 4], 16, 16);
        // A file that carries no textures of its own, as a BotW model does not.
        ResFile bare = BfresFile.Read(BfresImporterTests.TexturedQuad());
        bare.ExternalFiles.Clear();
        ModelDocument document = BfresImporter.Read(BfresFile.Write(bare), "q.bfres", readExample: _ => Source(), findTextures: (_, _, _) => new FoundTextures([], [], [("other_albedo", bntx)]));
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        ModelDocument added = editor.Apply(document, new AddMaterial(0, "o.bfres", "other", "Mt_Added"));
        Assert.NotNull(added.Textures.Single(t => t.Name == "other_albedo").Held);
        Assert.Contains(added.Images!, i => i.Name == "other_albedo");
        Assert.Equal(document, editor.Undo());
        Assert.Equal(before, editor.Write());
        Assert.NotNull(editor.Redo().Textures.Single(t => t.Name == "other_albedo").Held);
        Assert.Equal(2, BfresImporter.Read(editor.Write(), "q.bfres").Models[0].Materials.Count);
    }

    [Fact]
    public void AMaterialWhoseTexturesCannotBeBroughtIsNotAdded()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres", readExample: _ => Source(), findTextures: (_, _, _) => new FoundTextures([], [], [("other_albedo", [1, 2, 3])]));
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        Assert.ThrowsAny<Exception>(() => editor.Apply(document, new AddMaterial(0, "o.bfres", "other", "Mt_Added")));
        Assert.Equal(before, editor.Write());
        Assert.Null(editor.UndoLabel);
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
}
