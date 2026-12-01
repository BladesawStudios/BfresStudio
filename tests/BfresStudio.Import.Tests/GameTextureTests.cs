using BntxSharp;

namespace BfresStudio.Import.Tests;

public sealed class GameTextureTests : IDisposable
{
    private const int Side = 64;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "gametex-" + Guid.NewGuid().ToString("N"));

    private static byte[] Ramp()
    {
        byte[] rgba = new byte[Side * Side * 4];
        for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++) (rgba[(y * Side + x) * 4], rgba[(y * Side + x) * 4 + 1], rgba[(y * Side + x) * 4 + 3]) = ((byte)(x * 4), (byte)(y * 4), 255);
        return rgba;
    }

    // A model naming one texture it does not carry, found in a BNTX or a TXTG.
    private static ModelDocument Load(bool txtg)
    {
        TexturePlan plan = new(new StoredFormat("RGBA8", false), "RGBA", Side, Side, 1, TexturePacking.Colour, "");
        byte[] file = txtg ? TextureExport.Txtg(plan, Ramp(), Side, Side) : TextureExport.Bntx("standIn", plan, Ramp(), Side, Side);
        return BfresImporter.Read(BfresImporterTests.TexturedQuad("absent"), "q.bfres", name => name == "absent" ? file : null);
    }

    private static void AssertRamp(byte[] rgba)
    {
        int at = (40 * Side + 20) * 4;
        Assert.InRange(rgba[at], 72, 88);
        Assert.InRange(rgba[at + 1], 152, 168);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGameTextureCanBeStoredAnotherWayAndIsWrittenIntoTheMod(bool txtg)
    {
        ModelDocument document = Load(txtg);
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        ModelDocument changed = editor.Apply(document, new SetTextureFormat("absent", new StoredFormat("BC7", false)));
        TextureInfo now = Assert.Single(changed.Textures, t => t.Name == "absent");
        Assert.Equal((true, "BC7"), (now.Shared, now.Stored!.Value.Family));
        Assert.True(changed.HasHeldTextures);
        Assert.True(now.Source!.WriteGameFile);
        Assert.Equal(before, editor.Write());
        AssertRamp(BntxFile.Load(now.Held!).Textures[0].ToRgba8());

        string textures = Path.Combine(_folder, "TexToGo");
        Assert.Equal((1, textures), GameTextureFiles.Write(changed, TextureGame.Totk, Path.Combine(_folder, "Model", "q.bfres"), null, []));
        Assert.True(File.Exists(Path.Combine(textures, "absent.txtg")));
        Assert.Equal("RGBA8", editor.Undo().Textures.Single(t => t.Name == "absent").Stored!.Value.Family);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGameTextureCanBeReadThroughAnotherMappingAndBack(bool txtg)
    {
        ModelDocument document = Load(txtg);
        IModelEditor editor = document.Editor!;
        ModelDocument swapped = editor.Apply(document, new SetTextureChannels("absent", "BGRA"));
        TextureInfo now = swapped.Textures.Single(t => t.Name == "absent");
        Assert.Equal(("BGRA", "BGRA"), (now.Source!.Plan.Swizzle, now.Layout!.Swizzle));
        // Red and green trade places with blue in the file, so the shader reads what it read before.
        byte[] stored = BntxFile.Load(now.Held!).Textures[0].ToRgba8();
        int at = (40 * Side + 20) * 4;
        Assert.InRange(stored[at + 2], 72, 88);
        Assert.InRange(stored[at + 1], 152, 168);

        Assert.Equal(1, GameTextureFiles.Write(swapped, TextureGame.Totk, Path.Combine(_folder, "Model", "q.bfres"), null, []).Item1);
        ModelDocument back = editor.Apply(swapped, new SetTextureChannels("absent", "RGBA"));
        AssertRamp(BntxFile.Load(back.Textures.Single(t => t.Name == "absent").Held!).Textures[0].ToRgba8());
    }

    [Theory]
    [InlineData("RGB")]
    [InlineData("RGBX")]
    [InlineData("RGBA")]
    public void AMappingThatIsNoChangeOrNoMappingIsRefused(string swizzle)
    {
        ModelDocument document = Load(false);
        Assert.Throws<InvalidOperationException>(() => document.Editor!.Apply(document, new SetTextureChannels("absent", swizzle)));
    }

    [Theory]
    [InlineData(false, ImageFileKind.Png)]
    [InlineData(false, ImageFileKind.Dds)]
    [InlineData(true, ImageFileKind.Png)]
    [InlineData(true, ImageFileKind.PngStored)]
    [InlineData(true, ImageFileKind.Dds)]
    public void AGameTextureCanBeExported(bool txtg, ImageFileKind kind)
    {
        ModelDocument document = Load(txtg);
        List<string> skipped = [];
        var made = TextureImages.Make(document.Editor!.Write(), new HashSet<string> { "absent" }, kind, skipped, document.Textures);
        Assert.Equal("absent", Assert.Single(made).Name);
        Assert.NotEmpty(made[0].Bytes);
        Assert.Empty(skipped);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }
}
