using SarcSharp;

namespace BfresStudio.Import.Tests;

public sealed class BotwPacksTests : IDisposable
{
    private const string Entry = "Model/Hero.sbfres", Other = "Model/Other.sbfres";
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "packs-" + Guid.NewGuid().ToString("N"));

    private string Romfs => Path.Combine(_folder, "romfs");

    private string Mod => Path.Combine(_folder, "mod");

    private string GamePack => Path.Combine(Romfs, "Pack", "TitleBG.pack");

    private string ModPack => Path.Combine(Mod, "Pack", "TitleBG.pack");

    public BotwPacksTests()
    {
        Directory.CreateDirectory(Path.Combine(Romfs, "Pack"));
        File.WriteAllBytes(Path.Combine(Romfs, "Pack", "Bootup.pack"), []);
        FakeDump.Mark(Romfs);
        SarcFile pack = new();
        pack.Set(Entry, [1, 2, 3]);
        pack.Set(Other, [4, 5, 6]);
        File.WriteAllBytes(GamePack, pack.Write());
    }

    private PackedSave? Follow(string path, byte[] bytes) => BotwPacks.Follow(new ModelDocument(path, "Switch", "10", [], []), path, bytes, null, [Romfs]);

    [Fact]
    public void AModelTheGameKeepsInAPackGoesIntoTheModsCopy()
    {
        byte[] before = File.ReadAllBytes(GamePack);
        Assert.Equal(new PackedSave("TitleBG.pack", true), Follow(Path.Combine(Mod, "Model", "Hero.sbfres"), [7, 8]));
        SarcFile saved = SarcFile.FromFile(ModPack);
        Assert.Equal([7, 8], saved[Entry]!.Data);
        Assert.Equal([4, 5, 6], saved[Other]!.Data);
        Assert.Equal(before, File.ReadAllBytes(GamePack));
    }

    [Fact]
    public void ALaterSaveKeepsWhatTheModsPackAlreadyChanged()
    {
        Follow(Path.Combine(Mod, "Model", "Other.sbfres"), [9]);
        Follow(Path.Combine(Mod, "Model", "Hero.sbfres"), [7]);
        SarcFile saved = SarcFile.FromFile(ModPack);
        Assert.Equal([9], saved[Other]!.Data);
        Assert.Equal([7], saved[Entry]!.Data);
    }

    [Fact]
    public void OutsideAModTheUserIsToldWhichPackTheGameReads()
    {
        Assert.Equal(new PackedSave("TitleBG.pack", false), Follow(Path.Combine(_folder, "Hero.sbfres"), [7]));
        Assert.False(Directory.Exists(Mod));
    }

    [Fact]
    public void AModelTheGameReadsLooseTouchesNoPack()
    {
        Assert.Null(Follow(Path.Combine(Mod, "Model", "Loose.sbfres"), [7]));
        Assert.False(File.Exists(ModPack));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }
}
