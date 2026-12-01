using BfresSharp;
using BntxSharp;
using SarcSharp;
using Yaz0Sharp;

namespace BfresStudio.Import.Tests;

public sealed class ReplaceTextureTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "replace-" + Guid.NewGuid().ToString("N"));

    private static byte[] Grey(int side, byte level)
    {
        byte[] rgba = new byte[side * side * 4];
        for (int i = 0; i < rgba.Length; i += 4) (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (level, level, level, 255);
        return rgba;
    }

    private static TexturePlan Plan(TextureGame game, string name, int side, byte level) =>
        TextureRules.Plan(game, name, side, side, PictureTraitsReader.Measure(Grey(side, level), side, side));

    private static ModelDocument Add(ModelDocument document, TextureGame game, string name, int side, bool inTextureFile = false) =>
        document.Editor!.Apply(document, new AddTexture(name, side, side, Grey(side, 90), Plan(game, name, side, 90), InTextureFile: inTextureFile));

    private static ModelDocument Replace(ModelDocument document, TextureGame game, string name, int side)
    {
        TextureInfo texture = document.Textures.First(t => t.Name == name);
        byte[] picture = Grey(side, 200);
        TexturePlan plan = FormatChoices.Keep(Plan(game, name, side, 200), texture.Layout, game, name, PictureTraitsReader.Measure(picture, side, side));
        return document.Editor!.Apply(document, new ReplaceTexture(name, side, side, picture, plan));
    }

    private static ModelDocument Triangle(string path) => BfresImporter.Read(BfresImporterTests.Triangle(default), path);

    [Fact]
    public void ATextureTheFileCarriesTakesTheNewPictureUnderItsName()
    {
        ModelDocument added = Add(Triangle("t.bfres"), TextureGame.Oot, "Mt_A_Alb", 64);
        IModelEditor editor = added.Editor!;
        byte[] before = editor.Write();
        ModelDocument replaced = Replace(added, TextureGame.Oot, "Mt_A_Alb", 32);
        TextureInfo texture = Assert.Single(replaced.Textures);
        Assert.Equal(("Mt_A_Alb", 32, 32, 6, false), (texture.Name, texture.Width, texture.Height, texture.MipCount, texture.Shared));
        Assert.Equal(added.Textures[0].Layout, texture.Layout);
        Assert.True(texture.Source!.WriteGameFile);
        TextureInfo read = Assert.Single(BfresImporter.Read(editor.Write(), "t.bfres").Textures);
        Assert.Equal((32, texture.Format), (read.Width, read.Format));
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }

    [Fact]
    public void ATextureOfTheGamesFilesLeavesTheModelAsItIs()
    {
        ModelDocument empty = Triangle("t.bfres");
        byte[] plain = empty.Editor!.Write();
        ModelDocument added = Add(empty, TextureGame.Botw, "Rock_Alb", 64, inTextureFile: true);
        ModelDocument replaced = Replace(added, TextureGame.Botw, "Rock_Alb", 32);
        TextureInfo texture = Assert.Single(replaced.Textures);
        Assert.Equal((true, 32, 6), (texture.Shared, texture.Width, texture.MipCount));
        Assert.True(replaced.HasHeldTextures);
        Assert.NotSame(added.Textures[0].Source, texture.Source);
        Assert.False(PreparedCoverage.Of(added).Covers(PreparedCoverage.Of(replaced)));
        Assert.Equal(plain, replaced.Editor!.Write());
        // What a renderer is given has the texture in it, and giving it changes nothing.
        ModelDocument preview = BfresImporter.Read(replaced.Editor!.WritePreview(replaced), "t.bfres");
        Assert.Equal(32, Assert.Single(preview.Textures).Width);
        Assert.Equal(plain, replaced.Editor!.Write());
        Assert.Equal(64, Assert.Single(replaced.Editor!.Undo().Textures).Width);
    }

    // Read as RRRG, the picture's brightness is the grey and its alpha stays alpha, in the file and when it is taken up again.
    [Fact]
    public void AGreyAndAlphaTextureHoldsItsAlphaInGreen()
    {
        byte[] rgba = new byte[16 * 16 * 4];
        for (int i = 0; i < rgba.Length; i += 4) (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (200, 200, 200, 60);
        TexturePlan plan = new(new StoredFormat("BC5", false), "RRRG", 16, 16, 5, TexturePacking.LuminanceAlpha, "");
        BntxTexture made = TextureBaker.Bake("Mt_A_Alb", plan, rgba, 16, 16);
        byte[] stored = made.ToRgba8();
        Assert.Equal((200, 60), (stored[0], stored[1]));
        TextureSource again = TextureSource.FromStored(made.Name, plan.Target, TextureBaker.SwizzleOf(made), 16, 16, made.MipCount, stored);
        Assert.Equal(new byte[] { 200, 200, 200, 60 }, again.Rgba[..4]);
        Assert.Equal(TexturePacking.LuminanceAlpha, again.Plan.Packing);
    }

    // A replacement is stored as the file it replaces was, which for a TXTG is read from its header.
    [Theory]
    [InlineData("Mt_A_Alb")]
    [InlineData("Mt_A_Nrm")]
    [InlineData("Mt_A_Rgh")]
    public void ATxtgSaysHowItIsStored(string name)
    {
        TexturePlan plan = Plan(TextureGame.Totk, name, 64, 90);
        byte[] file = TextureExport.Txtg(plan, Grey(64, 90), 64, 64);
        TextureInfo texture = Assert.Single(TextureLoader.Load(new BfresSharp.Model.ResFile(), new HashSet<string> { name }, _ => file).Infos);
        Assert.Equal(new StoredLayout(plan.Target, plan.Swizzle), texture.Layout);
    }

    // A Breath of the Wild romfs with a numbered model, whose textures are in the file of its name without the number.
    private (string Romfs, string TexFile) Dump()
    {
        string romfs = Path.Combine(_folder, "romfs");
        Directory.CreateDirectory(Path.Combine(romfs, "Pack"));
        Directory.CreateDirectory(Path.Combine(romfs, "Model"));
        File.WriteAllBytes(Path.Combine(romfs, "Pack", "Bootup.pack"), [0]);
        ModelDocument held = Add(Add(Triangle("Rock.Tex.bfres"), TextureGame.Botw, "Rock_Alb", 64), TextureGame.Botw, "Rock_Nrm", 64);
        string tex = Path.Combine(romfs, "Model", "Rock.Tex.sbfres");
        File.WriteAllBytes(tex, Yaz0.Compress(held.Editor!.Write()));
        return (romfs, tex);
    }

    private static List<BntxTexture> Held(string file) => Held(File.ReadAllBytes(file));

    private static List<BntxTexture> Held(byte[] file)
    {
        var read = BfresFile.Read(Yaz0.Decompress(file));
        return [.. read.ExternalFiles.Values.Where(e => BntxFile.IsBntx(e.Data.Span)).SelectMany(e => BntxFile.Load(e.Data.Span).Textures)];
    }

    [Fact]
    public void BreathOfTheWildTexturesGoIntoTheModsTextureFileWithEveryMip()
    {
        (string romfs, string source) = Dump();
        byte[] original = File.ReadAllBytes(source);
        byte[] untouched = Held(source).First(t => t.Name == "Rock_Nrm").GetDeswizzledData(0);
        string mod = Path.Combine(_folder, "mod"), model = Path.Combine(mod, "Model", "Rock-01.sbfres");
        ModelDocument opened = Triangle(Path.Combine(romfs, "Model", "Rock-01.sbfres"));
        ModelDocument changed = Add(Add(opened, TextureGame.Botw, "Rock_Alb", 128, inTextureFile: true), TextureGame.Botw, "Rock_New_Alb", 16, inTextureFile: true);

        Assert.Equal((1, Path.Combine(mod, "Model")), GameTextureFiles.Write(changed, TextureGame.Botw, model, mod, [romfs]));

        string written = Path.Combine(mod, "Model", "Rock.Tex.sbfres");
        List<BntxTexture> saved = Held(written);
        Assert.Equal(["Rock_Alb", "Rock_New_Alb", "Rock_Nrm"], saved.Select(t => t.Name).Order(StringComparer.Ordinal));
        BntxTexture colour = saved.First(t => t.Name == "Rock_Alb");
        Assert.Equal((128, 8), (colour.Width, colour.MipCount));
        Assert.Equal(untouched, saved.First(t => t.Name == "Rock_Nrm").GetDeswizzledData(0));
        Assert.Equal(original, File.ReadAllBytes(source));

        // A later save with another texture changed keeps what the mod's file already has.
        ModelDocument again = Add(Triangle(model), TextureGame.Botw, "Rock_Nrm", 32, inTextureFile: true);
        GameTextureFiles.Write(again, TextureGame.Botw, model, null, [romfs]);
        saved = Held(written);
        Assert.Equal((128, 32), (saved.First(t => t.Name == "Rock_Alb").Width, saved.First(t => t.Name == "Rock_Nrm").Width));
        Assert.Equal(original, File.ReadAllBytes(source));
    }

    [Fact]
    public void BreathOfTheWildTexturesOfAPackGoIntoTheModsCopyOfThatPack()
    {
        (string romfs, string loose) = Dump();
        string source = Path.Combine(romfs, "Pack", "TitleBG.pack");
        SarcFile pack = new();
        pack.Set("Model/Rock.Tex.sbfres", File.ReadAllBytes(loose));
        pack.Set("Actor/Other.bin", [1, 2, 3]);
        pack.WriteTo(source);
        File.Delete(loose);
        byte[] original = File.ReadAllBytes(source);
        string mod = Path.Combine(_folder, "mod"), model = Path.Combine(mod, "Model", "Rock.sbfres"), written = Path.Combine(mod, "Pack", "TitleBG.pack");
        ModelDocument changed = Add(Triangle(Path.Combine(romfs, "Model", "Rock.sbfres")), TextureGame.Botw, "Rock_Alb", 128, inTextureFile: true);

        Assert.Equal((1, Path.Combine(mod, "Pack")), GameTextureFiles.Write(changed, TextureGame.Botw, model, mod, [romfs]));

        SarcFile saved = SarcFile.FromFile(written);
        Assert.Equal(128, Held(saved["Model/Rock.Tex.sbfres"]!.Data).First(t => t.Name == "Rock_Alb").Width);
        Assert.Equal([1, 2, 3], saved["Actor/Other.bin"]!.Data);
        Assert.False(File.Exists(Path.Combine(mod, "Model", "Rock.Tex.sbfres")));
        Assert.Equal(original, File.ReadAllBytes(source));

        // A later save builds on the mod's pack, whatever else the mod has changed in it.
        saved.Set("Actor/Other.bin", [4]);
        saved.WriteTo(written);
        ModelDocument again = Add(Triangle(model), TextureGame.Botw, "Rock_Nrm", 32, inTextureFile: true);
        GameTextureFiles.Write(again, TextureGame.Botw, model, null, [romfs]);
        saved = SarcFile.FromFile(written);
        List<BntxTexture> textures = Held(saved["Model/Rock.Tex.sbfres"]!.Data);
        Assert.Equal((128, 32), (textures.First(t => t.Name == "Rock_Alb").Width, textures.First(t => t.Name == "Rock_Nrm").Width));
        Assert.Equal([4], saved["Actor/Other.bin"]!.Data);
        Assert.Equal(original, File.ReadAllBytes(source));
    }

    [Fact]
    public void AModelWithNoTextureFileInTheGameSaysSo()
    {
        (string romfs, _) = Dump();
        ModelDocument changed = Add(Triangle(Path.Combine(romfs, "Model", "Tree.sbfres")), TextureGame.Botw, "Tree_Alb", 16, inTextureFile: true);
        Assert.Throws<InvalidOperationException>(() => GameTextureFiles.Write(changed, TextureGame.Botw, Path.Combine(_folder, "mod", "Model", "Tree.sbfres"), null, [romfs]));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }
}
