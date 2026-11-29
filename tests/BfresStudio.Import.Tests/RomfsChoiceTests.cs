using System.Buffers.Binary;
using System.Text;
using ZsDicSharp;

namespace BfresStudio.Import.Tests;

// Two made-up dumps whose dictionaries, like two games', open each other's files without an error and give wrong bytes.
public sealed class RomfsChoiceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bfresstudio-romfs-" + Guid.NewGuid().ToString("N"));
    private readonly string _totk, _oot;
    private readonly byte[] _plain;

    public RomfsChoiceTests()
    {
        byte[] own = Dictionary("FRES", 1);
        _totk = Dump("totk", Dictionary("WRNG", 2), "Nin_NX_NVN");
        _oot = Dump("oot", own, "Nin_Ounce_NVN2");
        _plain = own[..1024];
    }

    public void Dispose() => Directory.Delete(_folder, true);

    private static byte[] Dictionary(string start, int seed)
    {
        byte[] bytes = new byte[2048];
        new Random(seed).NextBytes(bytes);
        Encoding.ASCII.GetBytes(start, bytes);
        return bytes;
    }

    private string Dump(string name, byte[] dictionary, string shaderTarget)
    {
        string root = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.Combine(root, "Pack"));
        Directory.CreateDirectory(Path.Combine(root, "Shader"));
        File.WriteAllBytes(Path.Combine(root, "Pack", "ZsDic.pack.zs"), Archive("zs.zsdic", dictionary));
        File.WriteAllBytes(Path.Combine(root, "Shader", $"Model.product.{shaderTarget}.bfsha.zs"), [0]);
        return root;
    }

    // A BFRES header of the Switch layout and nothing after it; the version is what tells the two consoles apart.
    private static byte[] Header(uint version)
    {
        byte[] bytes = new byte[0x20];
        Encoding.ASCII.GetBytes("FRES    ", bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x08), version);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x0C), 0xFEFF);
        return bytes;
    }

    // An archive (SARC) of one file, with only the fields a reader follows.
    private static byte[] Archive(string name, byte[] file)
    {
        const int Table = 0x14, Node = 0x20, Names = 0x38, Data = 0x48;
        byte[] bytes = new byte[Data + file.Length];
        Encoding.ASCII.GetBytes("SARC", bytes);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x04), Table);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x0C), Data);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(Table + 0x06), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(Node + 0x0C), (uint)file.Length);
        Encoding.ASCII.GetBytes(name, bytes.AsSpan(Names));
        file.CopyTo(bytes, Data);
        return bytes;
    }

    private string Compressed(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using ZsDic dictionaries = ZsDic.FromRomfs(_oot);
        File.WriteAllBytes(path, dictionaries.Compress(_plain, path));
        return path;
    }

    [Theory]
    [InlineData("a.bfres.zs")]
    [InlineData("a.other.zs")]
    public void AFileInsideADumpOpensWithItsOwnDictionariesWhateverIsListedFirst(string name)
    {
        string path = Compressed(Path.Combine(_oot, "Model", name));
        Assert.Equal(_plain, ModelFiles.ReadBytes(path, [_totk, _oot]));
    }

    [Fact]
    public void AModsModelPassesOverDictionariesThatGiveWrongBytes()
    {
        string path = Compressed(Path.Combine(_folder, "mod", "Model", "a.bfres.zs"));
        Assert.Equal(_plain, ModelFiles.ReadBytes(path, [_totk, _oot]));
        Assert.Throws<InvalidDataException>(() => ModelFiles.ReadBytes(path, [_totk]));
    }

    [Fact]
    public void AFileIsSavedWithTheDictionariesOfItsGame()
    {
        string mod = Path.Combine(_folder, "mod", "Model", "a.bfres.zs");
        Assert.Equal(_oot, GameFolders.DictionariesFor(TextureGame.Oot, mod, [_totk, _oot]));
        Assert.Equal(_totk, GameFolders.DictionariesFor(TextureGame.Totk, mod, [_oot, _totk]));
        Assert.Null(GameFolders.DictionariesFor(TextureGame.Oot, mod, [_totk]));
        Assert.Equal(_oot, GameFolders.DictionariesFor(TextureGame.Oot, Path.Combine(_oot, "Model", "a.bfres.zs"), [_totk]));
    }

    [Fact]
    public void AModsGameIsLookedUpInThatGamesRomfsWhateverIsListedFirst()
    {
        string botw = Path.Combine(_folder, "botw"), mod = Path.Combine(_folder, "mod", "Model");
        Directory.CreateDirectory(Path.Combine(botw, "Pack"));
        File.WriteAllBytes(Path.Combine(botw, "Pack", "Bootup.pack"), [0]);
        string[] listed = [botw, _totk, _oot];
        Assert.Equal(_oot, GameFolders.For(Path.Combine(mod, "a.bfres.zs"), Header(0x000A0400), listed));
        Assert.Equal(_totk, GameFolders.For(Path.Combine(mod, "a.bfres.mc"), Header(0x000A0000), [_oot, botw, _totk]));
        Assert.Equal(botw, GameFolders.For(Path.Combine(mod, "a.sbfres"), Header(0x00050003), [_oot, _totk, botw]));
        // With none of the model's game listed, the first is still better than none.
        Assert.Equal(_totk, GameFolders.For(Path.Combine(mod, "a.bfres.zs"), Header(0x000A0400), [_totk, botw]));
    }

    [Fact]
    public void AFileInsideADumpBelongsToThatDump() =>
        Assert.Equal(_totk, GameFolders.For(Path.Combine(_totk, "Model", "a.bfres.zs"), Header(0x000A0400), [_oot]));
}
