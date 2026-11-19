using Yaz0Sharp;

namespace BfresStudio.Import.Tests;

public sealed class GameFoldersTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bfresstudio-games-" + Guid.NewGuid().ToString("N"));

    public GameFoldersTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    private string Make(string name, params string[] files)
    {
        string root = Path.Combine(_folder, name);
        foreach (string file in files)
        {
            string path = Path.Combine(root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, [0]);
        }

        Directory.CreateDirectory(root);
        return root;
    }

    [Fact]
    public void ADumpWithDictionariesAndSwitchOneShadersIsTearsOfTheKingdom()
    {
        string root = Make("totk", "Pack/ZsDic.pack.zs", "Shader/Model.Product.110.product.Nin_NX_NVN.bfsha.zs");
        Assert.Equal(ShadedGame.Totk, GameFolders.Of(root));
    }

    [Fact]
    public void ADumpWithDictionariesAndSwitchTwoShadersIsTheSwitchTwoGame()
    {
        string root = Make("oot", "Pack/ZsDic.pack.zs", "Shader/Model.Product.110.product.Nin_Ounce_NVN2.bfsha.zs");
        Assert.Equal(ShadedGame.Oot, GameFolders.Of(root));
    }

    [Fact]
    public void ADumpWithABootupPackAndNoDictionariesIsBreathOfTheWild()
    {
        string root = Make("botw", "Pack/Bootup.pack");
        Assert.Equal(ShadedGame.Botw, GameFolders.Of(root));
        Assert.True(GameFolders.Is(root));
    }

    [Fact]
    public void AFolderOfAnythingElseIsUnknown()
    {
        string root = Make("other", "Model/a.bfres");
        Assert.Equal(ShadedGame.Unknown, GameFolders.Of(root));
        Assert.False(GameFolders.Is(root));
    }

    [Fact]
    public void TheRomfsOfAModelFileIsTheNearestGameFolderAboveIt()
    {
        string root = Make("botw2", "Pack/Bootup.pack", "Model/Animal_Bear.sbfres");
        Assert.Equal(root, GameFolders.Find(Path.Combine(root, "Model", "Animal_Bear.sbfres")));
        Assert.Null(GameFolders.Find(Path.Combine(_folder, "nowhere", "a.bfres")));
    }

    [Fact]
    public void AYaz0FileIsReadDecompressedWithoutAnyRomfs()
    {
        byte[] plain = Enumerable.Range(0, 4096).Select(i => (byte)(i % 251)).ToArray();
        string path = Path.Combine(_folder, "Animal_Bear.sbfres");
        File.WriteAllBytes(path, Yaz0.Compress(plain));
        Assert.Equal(plain, ModelFiles.ReadBytes(path, []));
    }

    // Reads a real Breath of the Wild model, so it runs only when BFRESSTUDIO_BOTW_ROMFS names that game's romfs folder.
    [Fact]
    public void ABreathOfTheWildModelOpens()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_BOTW_ROMFS");
        string model = romfs is null ? "" : Path.Combine(romfs, "Model", "Animal_Bear.sbfres");
        if (!File.Exists(model)) return;
        ModelDocument document = BfresImporter.Load(model, [romfs!]);
        Assert.NotEmpty(document.Models);
        Assert.NotEmpty(document.Models[0].Shapes);
        Assert.NotEmpty(document.Models[0].Materials);
    }
}
