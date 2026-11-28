using BntxSharp;
using TxtgSharp;

namespace BfresStudio.Import.Tests;

public sealed class TextureFormatTests
{
    private const int Side = 64;

    private static IEnumerable<StoredFormat> Every() =>
        FormatChoices.Plain.Concat(FormatChoices.Astc).SelectMany(family => new[] { new StoredFormat(family, false), new StoredFormat(family, true) });

    // Smooth colour with a little blue, so every block format reads it back closely.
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

    private static TexturePlan Picked(TextureGame game, string name, StoredFormat format)
    {
        byte[] rgba = Ramp(Side);
        PictureTraits traits = PictureTraitsReader.Measure(rgba, Side, Side);
        return FormatChoices.Apply(TextureRules.Plan(game, name, Side, Side, traits), name, format, traits);
    }

    // The red ramp is kept by every format with two channels or more, and the brightness by one with a single channel, so two pixels of a row say whether the picture came through.
    private static void AssertRamp(byte[] top, int channels = 4)
    {
        Assert.Equal(Side * Side * 4, top.Length);
        (int low, int high) = channels == 1 ? (100, 159) : (32, 227);
        Assert.InRange(top[(32 * Side + 8) * 4], low - 20, low + 20);
        Assert.InRange(top[(32 * Side + 56) * 4], high - 20, high + 20);
    }

    // What the menu lists is exactly what a BNTX can say: every listed format is one the file format names.
    [Fact]
    public void EveryFormatListedForABntxGameIsStoredAndReadBackAsItself()
    {
        foreach (StoredFormat format in Every())
        {
            BntxTexture texture = TextureBaker.Bake("Mt_A_Alb", Picked(TextureGame.Oot, "Mt_A_Alb", format), Ramp(Side), Side, Side);
            Assert.True(FormatChoices.CanStore(TextureGame.Oot, format) == Enum.IsDefined(texture.Format), format.ToString());
            if (!FormatChoices.CanStore(TextureGame.Oot, format)) continue;
            Assert.Equal(format, TextureBaker.StoredFormatOf(texture));
            AssertRamp(texture.ToRgba8(), FormatChoices.Channels(format.Family));
        }
    }

    // A TXTG that cannot say a format says another one, so what is listed is what comes back unchanged.
    [Fact]
    public void EveryFormatListedForATxtgIsStoredAndReadBackAsItself()
    {
        foreach (StoredFormat format in Every())
        {
            TxtgFile file = TxtgFile.FromBytes(TextureExport.Txtg(Picked(TextureGame.Totk, "Mt_A_Alb", format), Ramp(Side), Side, Side));
            Assert.True(file.Format.TryGetTextureFormat(file.BlockInfo, out TexSharp.TextureFormat read, out bool srgb), format.ToString());
            bool same = read == TextureBaker.FormatOf(format.Family) && srgb == format.Srgb;
            Assert.True(FormatChoices.CanStore(TextureGame.Totk, format) == same, $"{format} reads back as {read}, sRGB {srgb}");
            if (same) AssertRamp(file.Render(0, 0), FormatChoices.Channels(format.Family));
        }
    }

    [Theory]
    [InlineData("Mt_A_Nrm", "BC5", true, 1f)]
    [InlineData("Mt_A_Spm", "BC5", true, null)]
    [InlineData("Mt_A_Alb", "BC1", false, null)]
    public void ASharedTextureSaysWhetherItsValuesAreLinearAndItsBlueRebuilt(string name, string family, bool linear, float? blue)
    {
        byte[] file = TextureExport.Txtg(Picked(TextureGame.Totk, name, new StoredFormat(family, false)), Ramp(Side), Side, Side);
        TextureImage image = Assert.Single(TextureLoader.Load(new BfresSharp.Model.ResFile(), new HashSet<string> { name }, _ => file).Images);
        Assert.Equal((linear, blue), (image.Linear, image.RebuiltBlue));
    }

    private static (IModelEditor Editor, ModelDocument Added) WithTexture(string name)
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(default), "t.bfres");
        byte[] rgba = Ramp(Side);
        TexturePlan plan = TextureRules.Plan(TextureGame.Oot, name, Side, Side, PictureTraitsReader.Measure(rgba, Side, Side));
        return (document.Editor!, document.Editor!.Apply(document, new AddTexture(name, Side, Side, rgba, plan)));
    }

    [Fact]
    public void AnAddedTextureTakesAPickedFormatAndGoesBackToTheAutomaticOne()
    {
        (IModelEditor editor, ModelDocument added) = WithTexture("Mt_New_Alb");
        byte[] before = editor.Write();
        TextureInfo automatic = Assert.Single(added.Textures);
        ModelDocument picked = editor.Apply(added, new SetTextureFormat("Mt_New_Alb", new StoredFormat("RGBA8", true)));
        TextureInfo info = Assert.Single(picked.Textures);
        Assert.Equal(("R8_G8_B8_A8_SRGB", new StoredFormat("RGBA8", true)), (info.Format, info.Stored));
        Assert.Equal(automatic.Source!.Base, info.Source!.Base);
        Assert.Same(automatic.Source.Rgba, info.Source.Rgba);
        Assert.NotSame(Assert.Single(added.Images!), Assert.Single(picked.Images!));
        Assert.Equal("R8_G8_B8_A8_SRGB", Assert.Single(BfresImporter.Read(editor.Write(), "t.bfres").Textures).Format);
        byte[] after = editor.Write();
        Assert.Throws<InvalidOperationException>(() => editor.Apply(picked, new SetTextureFormat("Mt_New_Alb", new StoredFormat("RGBA8", true))));
        Assert.Equal(after, editor.Write());
        ModelDocument back = editor.Apply(picked, new SetTextureFormat("Mt_New_Alb", null));
        Assert.Equal(automatic.Format, Assert.Single(back.Textures).Format);
        Assert.Equal(before, editor.Write());
        editor.Undo();
        Assert.Equal(after, editor.Write());
        editor.Undo();
        Assert.Equal(before, editor.Write());
        editor.Redo();
        Assert.Equal(after, editor.Write());
    }

    // A texture saved with the file has no picture behind it: what it holds is decoded once, and every later pick encodes that same picture.
    [Fact]
    public void ATextureAlreadyInTheFileIsEncodedAgainFromWhatItHolds()
    {
        (IModelEditor writer, _) = WithTexture("Mt_New_Nrm");
        ModelDocument document = BfresImporter.Read(writer.Write(), "t.bfres");
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        TextureInfo stored = Assert.Single(document.Textures);
        Assert.Null(stored.Source);
        Assert.Throws<InvalidOperationException>(() => editor.Apply(document, new SetTextureFormat("Mt_New_Nrm", null)));
        ModelDocument first = editor.Apply(document, new SetTextureFormat("Mt_New_Nrm", new StoredFormat("RGBA8", false)));
        TextureSource source = Assert.Single(first.Textures).Source!;
        Assert.False(source.HasAutomatic);
        Assert.True(source.WriteGameFile);
        Assert.Equal(stored.MipCount, Assert.Single(first.Textures).MipCount);
        ModelDocument second = editor.Apply(first, new SetTextureFormat("Mt_New_Nrm", new StoredFormat("BC7", false)));
        Assert.Same(source.Rgba, Assert.Single(second.Textures).Source!.Rgba);
        // X and Y are still where the selectors read them.
        BntxTexture texture = BntxFile.Load(TextureExport.Bntx("n", Assert.Single(second.Textures).Source!.Plan, source.Rgba, Side, Side)).Textures[0];
        AssertRamp(texture.ToRgba8());
        Assert.InRange(texture.ToRgba8()[(56 * Side + 32) * 4 + 1], 200, 245);
        editor.Undo();
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    [Fact]
    public void ATextureOfTheGamesTexFolderKeepsItsFormat()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(default), "t.bfres");
        ModelDocument listed = document with { Textures = [new TextureInfo("Mt_Game_Alb", "BC1_SRGB", 64, 64, 1, 1, 7, Shared: true)] };
        byte[] before = document.Editor!.Write();
        Assert.Throws<InvalidOperationException>(() => document.Editor.Apply(listed, new SetTextureFormat("Mt_Game_Alb", new StoredFormat("BC7", true))));
        Assert.Equal(before, document.Editor.Write());
    }

    // The view uploads textures again only when it is told to, so a change that leaves every count alone must still say so.
    [Fact]
    public void AChangeOfFormatIsUploadedAgain()
    {
        (_, ModelDocument added) = WithTexture("Mt_New_Alb");
        StudioState state = new();
        state.Open(added);
        List<bool> uploads = [];
        state.DocumentEdited += uploads.Add;
        state.Edit(new SetTextureFormat("Mt_New_Alb", new StoredFormat("RGBA8", true)));
        state.Undo();
        Assert.Equal([true, true], uploads);
    }
}
