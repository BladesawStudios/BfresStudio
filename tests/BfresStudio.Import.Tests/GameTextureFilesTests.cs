namespace BfresStudio.Import.Tests;

public sealed class GameTextureFilesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "textures-" + Guid.NewGuid().ToString("N"));

    private static ModelDocument Document(bool pending)
    {
        byte[] rgba = new byte[16 * 16 * 4];
        TexturePlan plan = TextureRules.Plan(TextureGame.Totk, "Test_Alb", 16, 16, PictureTraitsReader.Measure(rgba, 16, 16));
        TextureSource source = new(16, 16, rgba, plan, plan, HasAutomatic: true, WriteGameFile: pending);
        return new ModelDocument("m.bfres", "Switch", "10", [], [new TextureInfo("Test_Alb", "BC1", 16, 16, 1, 1, 1, Source: source)]);
    }

    private (int Written, string? Folder) Write(TextureGame? game, bool pending) =>
        GameTextureFiles.Write(Document(pending), game, Path.Combine(_folder, "m.bfres"), null, []);

    [Fact]
    public void ATextureToBeWrittenGoesNextToTheModel()
    {
        Assert.Equal((1, _folder), Write(TextureGame.Totk, true));
        Assert.True(File.Exists(Path.Combine(_folder, TextureExport.FileName(TextureGame.Totk, "Test_Alb"))));
    }

    // A second save of a model in a mod picks no folder: the model's own place says which mod it is.
    [Theory]
    [InlineData(TextureGame.Totk, "TexToGo")]
    [InlineData(TextureGame.Oot, "Tex")]
    public void ATextureOfAModelInAModGoesInTheModsTextureFolder(TextureGame game, string name)
    {
        string textures = Path.Combine(_folder, name);
        Assert.Equal((1, textures), GameTextureFiles.Write(Document(true), game, Path.Combine(_folder, "Model", "m.bfres"), null, []));
        Assert.True(File.Exists(Path.Combine(textures, TextureExport.FileName(game, "Test_Alb"))));
    }

    [Theory]
    [InlineData(TextureGame.Botw, true)]
    [InlineData(TextureGame.Totk, false)]
    [InlineData(null, true)]
    public void NothingIsWrittenWithoutATextureTheGameLooksForByName(TextureGame? game, bool pending)
    {
        Assert.Equal((0, null), Write(game, pending));
        Assert.False(Directory.Exists(_folder));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }
}
