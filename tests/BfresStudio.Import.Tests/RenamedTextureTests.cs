namespace BfresStudio.Import.Tests;

public sealed class RenamedTextureTests
{
    private static byte[] Grey(int size) => [.. Enumerable.Repeat((byte)128, size * size * 4)];

    private static (ModelDocument Document, IModelEditor Editor) WithTexture()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        IModelEditor editor = document.Editor!;
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_New_Alb", 16, 16, new PictureTraits(false, false, false));
        ModelDocument added = editor.Apply(document, new AddTexture("Mt_New_Alb", 16, 16, Grey(16), plan));
        return (editor.Apply(added, new SetMaterialTexture(0, 0, 0, "Mt_New_Alb")), editor);
    }

    [Fact]
    public void ARenamedTextureIsStillUsedByTheMaterialsThatUsedIt()
    {
        (ModelDocument pointed, IModelEditor editor) = WithTexture();
        byte[] before = editor.Write();
        ModelDocument renamed = editor.Apply(pointed, new RenameTexture("Mt_New_Alb", "Mt_Renamed_Alb"));
        Assert.DoesNotContain(renamed.Textures, t => t.Name == "Mt_New_Alb");
        Assert.Contains(renamed.Textures, t => t.Name == "Mt_Renamed_Alb");
        Assert.Equal("Mt_Renamed_Alb", renamed.Models[0].Materials[0].Textures[0].Texture);
        ModelDocument saved = BfresImporter.Read(editor.Write(), "q.bfres");
        Assert.Contains(saved.Textures, t => t.Name == "Mt_Renamed_Alb");
        Assert.DoesNotContain(saved.Textures, t => t.Name == "Mt_New_Alb");
        Assert.Equal("Mt_Renamed_Alb", saved.Models[0].Materials[0].Textures[0].Texture);
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    [Fact]
    public void ARenameThatWouldClashOrNameNothingIsRefused()
    {
        (ModelDocument pointed, IModelEditor editor) = WithTexture();
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_Other_Alb", 16, 16, new PictureTraits(false, false, false));
        ModelDocument two = editor.Apply(pointed, new AddTexture("Mt_Other_Alb", 16, 16, Grey(16), plan));
        Assert.Throws<InvalidOperationException>(() => editor.Apply(two, new RenameTexture("Mt_New_Alb", "Mt_Other_Alb")));
        Assert.Throws<InvalidOperationException>(() => editor.Apply(two, new RenameTexture("Mt_New_Alb", "  ")));
        Assert.Throws<InvalidOperationException>(() => editor.Apply(two, new RenameTexture("Missing", "Anything")));
    }

    [Fact]
    public void AGameTextureCannotBeRenamed()
    {
        (ModelDocument pointed, IModelEditor editor) = WithTexture();
        ModelDocument listed = pointed with { Textures = [.. pointed.Textures, new TextureInfo("Mt_Game_Alb", "BC1_SRGB", 64, 64, 1, 1, 7, Shared: true)] };
        Assert.Throws<InvalidOperationException>(() => editor.Apply(listed, new RenameTexture("Mt_Game_Alb", "Mt_Mine_Alb")));
    }
}
