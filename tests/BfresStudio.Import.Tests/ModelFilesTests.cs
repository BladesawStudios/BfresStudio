using ZsDicSharp;

namespace BfresStudio.Import.Tests;

public sealed class ModelFilesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bfresstudio-files-" + Guid.NewGuid().ToString("N"));

    public ModelFilesTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void AFileThatIsNotCompressedIsReadAsItIs()
    {
        string path = Path.Combine(_folder, "a.bfres");
        File.WriteAllBytes(path, [1, 2, 3, 4, 5, 6, 7, 8]);
        Assert.Equal<byte>([1, 2, 3, 4, 5, 6, 7, 8], ModelFiles.ReadBytes(path, []));
    }

    [Fact]
    public void ACompressedFileNoSourceCanOpenSaysWhatIsNeeded()
    {
        string path = Path.Combine(_folder, "a.bfres.zs");
        using ZsDic none = ZsDic.Dictionaryless();
        File.WriteAllBytes(path, none.Compress(new byte[256], ZsDictionary.None));
        // A missing folder and a folder whose dictionary pack is not a pack are both skipped without an error of their own.
        string broken = Path.Combine(_folder, "broken");
        Directory.CreateDirectory(Path.Combine(broken, "Pack"));
        File.WriteAllBytes(Path.Combine(broken, "Pack", "ZsDic.pack.zs"), [0]);
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => ModelFiles.ReadBytes(path, [Path.Combine(_folder, "missing"), broken]));
        Assert.Contains("dictionary sources", error.Message);
    }

    [Fact]
    public void TheRomfsIsFoundAboveTheFile()
    {
        string pack = Path.Combine(_folder, "Pack");
        Directory.CreateDirectory(pack);
        File.WriteAllBytes(Path.Combine(pack, "ZsDic.pack.zs"), [0]);
        string models = Path.Combine(_folder, "Model");
        Directory.CreateDirectory(models);
        Assert.Equal(_folder, ModelFiles.FindRomfs(Path.Combine(models, "a.bfres.zs")));
    }
}
