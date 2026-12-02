using BntxSharp;
using TxtgSharp;

namespace BfresStudio.Import.Tests;

public sealed class TextureLayerTests
{
    private static byte[] Solid(int size, byte value) => [.. Enumerable.Repeat(value, size * size * 4)];

    // A BNTX of three layers, the first grey and the others a darker grey each.
    private static byte[] ThreeLayers()
    {
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_Layers_Alb", 16, 16, new PictureTraits(false, false, false));
        BntxTexture texture = TextureBaker.Bake("Mt_Layers_Alb", plan, Solid(16, 200), 16, 16);
        byte[] first = texture.Data;
        long stride = texture.ArraySliceStride;
        texture.ArrayLength = 3;
        texture.Data = new byte[stride * 3];
        for (int layer = 0; layer < 3; layer++) Array.Copy(first, 0, texture.Data, stride * layer, Math.Min(first.Length, stride));

        BntxFile file = new() { Name = "layers" };
        file.Textures.Add(texture);
        return file.Save();
    }

    private static (ModelDocument Document, IModelEditor Editor) Open()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        IModelEditor editor = document.Editor!;
        return (editor.Apply(document, new AddGameTexture("Mt_Layers_Alb", ThreeLayers(), false)), editor);
    }

    private static byte FirstRed(ShadedFrame? frame) => frame!.Rgba[0];

    [Fact]
    public void AnArrayTextureShowsEachLayerAndReplacingOneLeavesTheOthers()
    {
        (ModelDocument document, IModelEditor editor) = Open();
        TextureInfo info = document.Textures.Single(t => t.Name == "Mt_Layers_Alb");
        Assert.True(info.Layered);
        Assert.Equal(3, info.ArrayLength);
        byte before = FirstRed(editor.LayerPicture(document, info.Name, 0));
        ModelDocument replaced = editor.Apply(document, new ReplaceTextureLayer(info.Name, 1, 16, 16, Solid(16, 30)));
        Assert.Equal(before, FirstRed(editor.LayerPicture(replaced, info.Name, 0)));
        Assert.Equal(before, FirstRed(editor.LayerPicture(replaced, info.Name, 2)));
        Assert.True(FirstRed(editor.LayerPicture(replaced, info.Name, 1)) < before - 100, "the replaced layer is darker");
        Assert.NotSame(document, replaced);
    }

    [Fact]
    public void ReplacingALayerCanBeUndoneAndIsSaved()
    {
        (ModelDocument document, IModelEditor editor) = Open();
        byte[] bytes = editor.Write();
        ModelDocument replaced = editor.Apply(document, new ReplaceTextureLayer("Mt_Layers_Alb", 2, 16, 16, Solid(16, 30)));
        Assert.NotEqual(bytes, editor.Write());
        ModelDocument read = BfresImporter.Read(editor.Write(), "q.bfres");
        Assert.True(FirstRed(read.Editor!.LayerPicture(read, "Mt_Layers_Alb", 2)) < 100);
        editor.Undo();
        Assert.Equal(bytes, editor.Write());
        Assert.NotNull(replaced);
    }

    [Fact]
    public void ALayerThatIsNotThereOrATextureWithoutLayersIsRefused()
    {
        (ModelDocument document, IModelEditor editor) = Open();
        Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new ReplaceTextureLayer("Mt_Layers_Alb", 3, 16, 16, Solid(16, 30))));
        Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new ReplaceTextureLayer("Mt_Layers_Alb", -1, 16, 16, Solid(16, 30))));
        TextureInfo plain = document.Textures.First(t => !t.Layered);
        Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new ReplaceTextureLayer(plain.Name, 0, 16, 16, Solid(16, 30))));
    }

    [Fact]
    public void AnArrayIsExportedAsOnePicturePerLayer()
    {
        (ModelDocument document, IModelEditor editor) = Open();
        List<(string Name, byte[] Bytes)> made = TextureImages.Make(editor.Write(), new HashSet<string> { "Mt_Layers_Alb" }, ImageFileKind.Png, null, document.Textures);
        Assert.Equal(["Mt_Layers_Alb_layer0", "Mt_Layers_Alb_layer1", "Mt_Layers_Alb_layer2"], made.Select(m => m.Name));
    }

    private static byte[] TwoLayerTxtg() => TxtgFile.Create(16, 16, TxtgFormat.R8G8B8A8Unorm, [new TxtgSurfaceData(0, 0, Solid(16, 200)), new TxtgSurfaceData(1, 0, Solid(16, 200))]).ToBytes();

    [Fact]
    public void ALayerOfAGameTextureIsHeldAndWrittenAsTheFileItCameIn()
    {
        (ModelDocument document, IModelEditor editor) = Open();
        byte[] original = TwoLayerTxtg();
        ModelDocument shared = document with { Textures = [.. document.Textures, new TextureInfo("Mt_Game_Alb", "R8G8B8A8Unorm", 16, 16, 1, 2, 1, Shared: true) { Original = original }] };
        byte before = FirstRed(editor.LayerPicture(shared, "Mt_Game_Alb", 1));
        ModelDocument replaced = editor.Apply(shared, new ReplaceTextureLayer("Mt_Game_Alb", 1, 16, 16, Solid(16, 30)));
        Assert.True(FirstRed(editor.LayerPicture(replaced, "Mt_Game_Alb", 1)) < before - 100);
        Assert.Equal(before, FirstRed(editor.LayerPicture(replaced, "Mt_Game_Alb", 0)));
        string folder = Path.Combine(Path.GetTempPath(), "layers-" + Guid.NewGuid().ToString("N"));
        try
        {
            (int written, _) = GameTextureFiles.Write(replaced, TextureGame.Totk, Path.Combine(folder, "Model", "q.bfres.mc"), folder, []);
            Assert.Equal(1, written);
            TxtgFile saved = TxtgFile.FromBytes(File.ReadAllBytes(Path.Combine(folder, "TexToGo", "Mt_Game_Alb.txtg")));
            Assert.Equal(2, saved.LayerCount);
            Assert.True(saved.Render(1)[0] < 100);
            Assert.True(saved.Render(0)[0] > 150);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
