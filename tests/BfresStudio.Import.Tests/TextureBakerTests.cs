using BntxSharp;

namespace BfresStudio.Import.Tests;

public sealed class TextureBakerTests
{
    // A smooth ramp: red across, green down, blue constant, alpha opaque.
    private static byte[] Ramp(int size)
    {
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = (y * size + x) * 4;
                (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = ((byte)(x * 255 / (size - 1)), (byte)(y * 255 / (size - 1)), 128, 255);
            }

        return rgba;
    }

    [Theory]
    [InlineData("Rock_A_Alb", TextureGame.Totk, "BC1")]
    [InlineData("Rock_A_Mtl", TextureGame.Totk, "BC4")]
    [InlineData("Npc_Hero_Nrm", TextureGame.Totk, "BC5")]
    [InlineData("Mt_Foo_Rgh", TextureGame.Oot, "BC4")]
    [InlineData("Mt_Foo_Nrm", TextureGame.Oot, "ASTC_5x5")]
    public void ABakedTextureIsInTheGamesFormatWithAFullMipChainAndReadsBack(string name, TextureGame game, string family)
    {
        byte[] rgba = Ramp(64);
        TexturePlan plan = TextureRules.Plan(game, name, 64, 64, new PictureTraits(false, false, false));
        Assert.Equal(family, plan.Target.Family);
        BntxTexture texture = TextureBaker.Bake(name, plan, rgba, 64, 64);
        Assert.Equal(7, texture.MipCount);
        Assert.Equal(64, texture.Width);
        byte[] top = texture.ToRgba8();
        Assert.Equal(64 * 64 * 4, top.Length);
        // The ramp is smooth, so a block format reads back close to what went in (the channel the format keeps).
        int middle = (32 * 64 + 32) * 4;
        if (plan.Packing == TexturePacking.Colour) Assert.InRange(top[middle], 112, 143);
        else Assert.InRange(top[middle], 100, 155);
    }

    [Fact]
    public void AnEditorAddsATextureToTheEmbeddedBntxAndUndoRestoresTheFile()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        byte[] rgba = Ramp(32);
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_New_Alb", 32, 32, PictureTraitsReader.Measure(rgba, 32, 32));
        ModelDocument added = editor.Apply(document, new AddTexture("Mt_New_Alb", 32, 32, rgba, plan));
        Assert.Equal(document.Textures.Count + 1, added.Textures.Count);
        Assert.Contains(added.Textures, t => t.Name == "Mt_New_Alb" && t.Width == 32);
        ModelDocument reread = BfresImporter.Read(editor.Write(), "q.bfres");
        Assert.Contains(reread.Textures, t => t.Name == "Mt_New_Alb");
        Assert.Throws<InvalidOperationException>(() => editor.Apply(added, new AddTexture("Mt_New_Alb", 32, 32, rgba, plan)));
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    [Fact]
    public void TraitsTellAGreyMapAnAlphaPictureAndANormalMapApart()
    {
        byte[] grey = new byte[16 * 16 * 4], alpha = new byte[16 * 16 * 4], normal = new byte[16 * 16 * 4];
        for (int i = 0; i < 16 * 16; i++)
        {
            (grey[i * 4], grey[i * 4 + 1], grey[i * 4 + 2], grey[i * 4 + 3]) = (90, 90, 90, 255);
            (alpha[i * 4], alpha[i * 4 + 1], alpha[i * 4 + 2], alpha[i * 4 + 3]) = (200, 30, 40, 100);
            (normal[i * 4], normal[i * 4 + 1], normal[i * 4 + 2], normal[i * 4 + 3]) = (128, 128, 255, 255);
        }

        Assert.True(PictureTraitsReader.Measure(grey, 16, 16).IsGrey);
        Assert.True(PictureTraitsReader.Measure(alpha, 16, 16).HasAlpha);
        Assert.True(PictureTraitsReader.Measure(normal, 16, 16).LooksLikeNormalMap);
        Assert.False(PictureTraitsReader.Measure(alpha, 16, 16).LooksLikeNormalMap);
    }

    [Fact]
    public void ATxtgMadeFromAPictureReadsBackInTheChosenFormatWithItsSelectors()
    {
        byte[] rgba = Ramp(64);
        TexturePlan plan = TextureRules.Plan(TextureGame.Totk, "Rock_A_Mtl", 64, 64, new PictureTraits(false, false, false));
        TxtgSharp.TxtgFile txtg = TxtgSharp.TxtgFile.FromBytes(TextureExport.Txtg(plan, rgba, 64, 64));
        Assert.Equal((64, 64, 7), (txtg.Width, txtg.Height, txtg.MipCount));
        Assert.Equal(TxtgSharp.TxtgFormat.Bc4Unorm, txtg.Format);
        Assert.Equal(TextureRules.Swizzle(TextureGame.Totk, "Rock_A_Mtl", "BC4"), SelectorLetters(txtg.ChannelSelectors));
        Assert.Equal(64 * 64 * 4, TxtgSharp.TxtgFileTexExtensions.ToRgba8(txtg).Length);
    }

    private static string SelectorLetters((byte R, byte G, byte B, byte A) s) => string.Concat(new[] { s.R, s.G, s.B, s.A }.Select(v => "RGBA01"[v]));

    [Fact]
    public void ATextureCanBeAddedToAFileWithNoBntxAndAMaterialSlotCanBePointedAtIt()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(default), "t.bfres");
        IModelEditor editor = document.Editor!;
        byte[] rgba = Ramp(16);
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_New_Alb", 16, 16, new PictureTraits(false, false, false));
        ModelDocument added = editor.Apply(document, new Batch("Two", [new AddTexture("Mt_New_Alb", 16, 16, rgba, plan), new AddTexture("Mt_New_Rgh", 16, 16, rgba, plan)]));
        Assert.Equal(2, added.Textures.Count);
        Assert.Equal(2, BfresImporter.Read(editor.Write(), "t.bfres").Textures.Count);
        editor.Undo();
        Assert.Empty(BfresImporter.Read(editor.Write(), "t.bfres").Textures);
    }

    // A texture the file carries can be removed again (the BNTX goes with its last texture), a texture a material still uses cannot, and undo restores the file byte for byte.
    [Fact]
    public void AnAddedTextureCanBeDeletedUnlessAMaterialUsesItAndUndoRestoresTheFile()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_New_Alb", 16, 16, new PictureTraits(false, false, false));
        ModelDocument two = editor.Apply(editor.Apply(document, new AddTexture("Mt_New_Alb", 16, 16, Ramp(16), plan)), new AddTexture("Mt_Other_Alb", 16, 16, Ramp(16), plan));
        byte[] withTwo = editor.Write();
        ModelDocument one = editor.Apply(two, new DeleteTexture("Mt_New_Alb"));
        Assert.DoesNotContain(one.Textures, t => t.Name == "Mt_New_Alb");
        Assert.DoesNotContain(BfresImporter.Read(editor.Write(), "q.bfres").Textures, t => t.Name == "Mt_New_Alb");
        Assert.Throws<InvalidOperationException>(() => editor.Apply(one, new DeleteTexture("Mt_New_Alb")));
        editor.Undo();
        Assert.Equal(withTwo, editor.Write());
        // A texture a material uses can be deleted too: the slot is cleared, and undo points it back.
        ModelDocument pointed = editor.Apply(two, new SetMaterialTexture(0, 0, 0, "Mt_New_Alb"));
        byte[] pointedBytes = editor.Write();
        ModelDocument cleared = editor.Apply(pointed, new DeleteTexture("Mt_New_Alb"));
        Assert.Equal("", cleared.Models[0].Materials[0].Textures[0].Texture);
        Assert.Equal("", BfresImporter.Read(editor.Write(), "q.bfres").Models[0].Materials[0].Textures[0].Texture);
        editor.Undo();
        Assert.Equal(pointedBytes, editor.Write());
        editor.Undo();
        editor.Undo();
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    // A texture of the game's Tex folder is not in the file: deleting it clears the slots that name it and takes it off the list, and the file is otherwise untouched.
    [Fact]
    public void ATextureOfTheGamesTexFolderLosesItsReferencesAndLeavesTheList()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        IModelEditor editor = document.Editor!;
        ModelDocument pointed = editor.Apply(document, new SetMaterialTexture(0, 0, 0, "Mt_Game_Alb"));
        ModelDocument listed = pointed with { Textures = [.. pointed.Textures, new TextureInfo("Mt_Game_Alb", "BC1_SRGB", 64, 64, 1, 1, 7, Shared: true)] };
        byte[] bytes = editor.Write();
        ModelDocument gone = editor.Apply(listed, new DeleteTexture("Mt_Game_Alb"));
        Assert.DoesNotContain(gone.Textures, t => t.Name == "Mt_Game_Alb");
        Assert.Equal("", gone.Models[0].Materials[0].Textures[0].Texture);
        Assert.Equal("", BfresImporter.Read(editor.Write(), "q.bfres").Models[0].Materials[0].Textures[0].Texture);
        editor.Undo();
        Assert.Equal(bytes, editor.Write());
    }

    [Fact]
    public void DeletingTheLastTextureTakesItsBntxOutOfTheFileAndUndoBringsItBack()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(default), "t.bfres");
        IModelEditor editor = document.Editor!;
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_New_Alb", 16, 16, new PictureTraits(false, false, false));
        ModelDocument added = editor.Apply(document, new AddTexture("Mt_New_Alb", 16, 16, Ramp(16), plan));
        byte[] withIt = editor.Write();
        ModelDocument gone = editor.Apply(added, new DeleteTexture("Mt_New_Alb"));
        Assert.Empty(gone.Textures);
        Assert.Empty(BfresImporter.Read(editor.Write(), "t.bfres").Textures);
        editor.Undo();
        Assert.Equal(withIt, editor.Write());
        Assert.Single(BfresImporter.Read(editor.Write(), "t.bfres").Textures);
    }

    // A texture that is already a BNTX is copied into the file as it is, in the format it had, and a name the file has is refused.
    [Fact]
    public void ATextureOfAnExistingBntxIsCopiedAsItIs()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(default), "t.bfres");
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_Game_Alb", 32, 32, new PictureTraits(false, false, false));
        byte[] bntx = TextureExport.Bntx("Mt_Game_Alb", plan, Ramp(32), 32, 32);
        ModelDocument added = editor.Apply(document, new AddGameTexture("Mt_Game_Alb", bntx));
        TextureInfo info = Assert.Single(added.Textures);
        Assert.Equal("Mt_Game_Alb", info.Name);
        Assert.Equal(BntxSharp.BntxFile.Load(bntx).Textures[0].Format.ToString(), info.Format);
        Assert.Throws<InvalidOperationException>(() => editor.Apply(added, new AddGameTexture("Mt_Game_Alb", bntx)));
        Assert.Throws<InvalidOperationException>(() => editor.Apply(added, new AddGameTexture("Missing", bntx)));
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    // A picked game texture file gives its textures: every texture of a BNTX with its bytes, a TXTG as a decoded picture named for the file.
    [Fact]
    public void GameTextureFilesAreReadAsBntxTexturesOrTxtgPictures()
    {
        string folder = Path.Combine(Path.GetTempPath(), "game-tex-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            TexturePlan plan = TextureRules.Plan(TextureGame.Totk, "Mt_Game_Alb", 32, 32, new PictureTraits(false, false, false));
            File.WriteAllBytes(Path.Combine(folder, "Mt_Game_Alb.bntx"), TextureExport.Bntx("Mt_Game_Alb", plan, Ramp(32), 32, 32));
            File.WriteAllBytes(Path.Combine(folder, "Mt_Other_Alb.txtg"), TextureExport.Txtg(plan, Ramp(32), 32, 32));
            var bntx = TextureBaker.ReadGameFile(Path.Combine(folder, "Mt_Game_Alb.bntx"), []);
            Assert.Equal("Mt_Game_Alb", Assert.Single(bntx.Bntx).Name);
            Assert.Empty(bntx.Pictures);
            var txtg = TextureBaker.ReadGameFile(Path.Combine(folder, "Mt_Other_Alb.txtg"), []);
            (string name, LoadedPicture picture) = Assert.Single(txtg.Pictures);
            Assert.Equal("Mt_Other_Alb", name);
            Assert.Equal((32, 32), (picture.Width, picture.Height));
            File.WriteAllText(Path.Combine(folder, "notes.bntx"), "nope");
            Assert.ThrowsAny<Exception>(() => TextureBaker.ReadGameFile(Path.Combine(folder, "notes.bntx"), []));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AMaterialSlotCanBePointedAtAnAddedTextureAndUndoRestoresTheFile()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_New_Alb", 16, 16, new PictureTraits(false, false, false));
        ModelDocument added = editor.Apply(document, new AddTexture("Mt_New_Alb", 16, 16, Ramp(16), plan));
        ModelDocument pointed = editor.Apply(added, new SetMaterialTexture(0, 0, 0, "Mt_New_Alb"));
        Assert.Equal("Mt_New_Alb", pointed.Models[0].Materials[0].Textures[0].Texture);
        Assert.Equal("Mt_New_Alb", BfresImporter.Read(editor.Write(), "q.bfres").Models[0].Materials[0].Textures[0].Texture);
        Assert.Throws<InvalidOperationException>(() => editor.Apply(pointed, new SetMaterialTexture(0, 0, 0, "Mt_New_Alb")));
        editor.Undo();
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    [Theory]
    [InlineData(ImageFileKind.Png)]
    [InlineData(ImageFileKind.PngStored)]
    [InlineData(ImageFileKind.Dds)]
    public void AnAddedTextureIsExportedAsAnImageFileThatReadsBack(ImageFileKind kind)
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(default), "t.bfres");
        IModelEditor editor = document.Editor!;
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, "Mt_New_Alb", 16, 16, new PictureTraits(false, false, false));
        editor.Apply(document, new AddTexture("Mt_New_Alb", 16, 16, Ramp(16), plan));
        string folder = Path.Combine(Path.GetTempPath(), "bfresstudio_img_" + Guid.NewGuid().ToString("N"));
        try
        {
            List<string> skipped = [];
            List<string> paths = TextureImages.Write(editor.Write(), new HashSet<string> { "Mt_New_Alb", "Missing" }, kind, folder, skipped);
            string path = Assert.Single(paths);
            Assert.EndsWith(TextureImages.Extension(kind), path);
            Assert.Single(skipped);
            byte[] bytes = File.ReadAllBytes(path);
            if (kind == ImageFileKind.Dds) Assert.True(TexSharp.DdsImage.IsDds(bytes));
            else
            {
                LoadedPicture picture = TextureBaker.Read(path);
                Assert.Equal((16, 16), (picture.Width, picture.Height));
            }
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
