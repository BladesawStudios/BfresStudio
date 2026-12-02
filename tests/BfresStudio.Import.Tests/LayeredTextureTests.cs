namespace BfresStudio.Import.Tests;

public sealed class LayeredTextureTests
{
    private static byte[] Solid(byte value) => [.. Enumerable.Range(0, 16 * 16 * 4).Select(i => i % 4 == 3 ? (byte)255 : value)];

    private static IReadOnlyList<byte[]> Shades(int count) => [.. Enumerable.Range(0, count).Select(i => Solid((byte)(250 - i * 40)))];

    private static (ModelDocument Document, IModelEditor Editor) Make(TextureGame game, LayeredKind kind, int count)
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        TexturePlan plan = TextureRules.Plan(game, "Mt_Made_Alb", 16, 16, new PictureTraits(false, false, false));
        return (document.Editor!.Apply(document, new AddLayeredTexture("Mt_Made_Alb", game, kind, 16, 16, Shades(count), plan)), document.Editor!);
    }

    [Theory]
    [InlineData(TextureGame.Botw, LayeredKind.Array, 3)]
    [InlineData(TextureGame.Oot, LayeredKind.Array, 3)]
    [InlineData(TextureGame.Totk, LayeredKind.Array, 4)]
    [InlineData(TextureGame.Oot, LayeredKind.Cube, 6)]
    [InlineData(TextureGame.Botw, LayeredKind.Volume, 5)]
    [InlineData(TextureGame.Totk, LayeredKind.Cube, 6)]
    [InlineData(TextureGame.Oot, LayeredKind.Array, 6)]
    [InlineData(TextureGame.Oot, LayeredKind.Array, 5)]
    public void EachLayerKeepsItsOwnPicture(TextureGame game, LayeredKind kind, int count)
    {
        (ModelDocument document, IModelEditor editor) = Make(game, kind, count);
        TextureInfo info = document.Textures.Single(t => t.Name == "Mt_Made_Alb");
        Assert.Equal(count, info.Steps);
        Assert.NotNull(info.Held);
        for (int layer = 0; layer < count; layer++)
            Assert.InRange(editor.LayerPicture(document, info.Name, layer)!.Rgba[0], 250 - layer * 40 - 12, 250 - layer * 40 + 12);
        Assert.Contains(document.Images!, i => i.Name == info.Name);
    }

    [Fact]
    public void ACubeNeedsSixPicturesAndAnArrayTwo()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_Made_Alb", 16, 16, new PictureTraits(false, false, false));
        Assert.Throws<InvalidOperationException>(() => document.Editor!.Apply(document, new AddLayeredTexture("Mt_Made_Alb", TextureGame.Oot, LayeredKind.Cube, 16, 16, Shades(5), plan)));
        Assert.Throws<InvalidOperationException>(() => document.Editor!.Apply(document, new AddLayeredTexture("Mt_Made_Alb", TextureGame.Oot, LayeredKind.Array, 16, 16, Shades(1), plan)));
    }

    [Fact]
    public void AMaterialSlotCanShowAnotherLayerAndItIsUndone()
    {
        (ModelDocument document, IModelEditor editor) = Make(TextureGame.Oot, LayeredKind.Array, 3);
        document = editor.Apply(document, new SetMaterialTexture(0, 0, 0, "Mt_Made_Alb"));
        byte[] bytes = editor.Write();
        ModelDocument shown = editor.Apply(document, new SetSlotLayer(0, 0, 0, 2));
        MaterialTexture slot = shown.Models[0].Materials[0].Textures[0];
        Assert.Equal(("Mt_Made_Alb", 2, "2:Mt_Made_Alb"), (slot.Texture, slot.Layer, slot.Shown));
        Assert.InRange(shown.Images!.Single(i => i.Name == slot.Shown).Levels[0][0], 160 - 12, 160 + 12);
        Assert.Equal(bytes, editor.Write());
        Assert.Equal(0, editor.Undo().Models[0].Materials[0].Textures[0].Layer);
        Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new SetSlotLayer(0, 0, 0, 3)));
    }

    [Fact]
    public void ReplacingALayerRefreshesTheOneASlotShows()
    {
        (ModelDocument document, IModelEditor editor) = Make(TextureGame.Botw, LayeredKind.Array, 3);
        document = editor.Apply(editor.Apply(document, new SetMaterialTexture(0, 0, 0, "Mt_Made_Alb")), new SetSlotLayer(0, 0, 0, 1));
        document = editor.Apply(document, new ReplaceTextureLayer("Mt_Made_Alb", 1, 16, 16, Solid(20)));
        Assert.True(document.Images!.Single(i => i.Name == "1:Mt_Made_Alb").Levels[0][0] < 60);
    }

    [Fact]
    public void ALayeredTextureIsWrittenAsTheGameKeepsIt()
    {
        foreach ((TextureGame game, LayeredKind kind, string extension) in new[] { (TextureGame.Totk, LayeredKind.Array, ".txtg"), (TextureGame.Totk, LayeredKind.Cube, ".bntx"), (TextureGame.Oot, LayeredKind.Array, ".bntx") })
        {
            (ModelDocument document, _) = Make(game, kind, kind == LayeredKind.Cube ? 6 : 3);
            Assert.EndsWith(extension, TextureExport.FileName(game, "x", document.Textures.Single(t => t.Name == "Mt_Made_Alb").Held));
        }
    }
}
