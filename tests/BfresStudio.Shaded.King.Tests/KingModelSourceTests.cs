namespace BfresStudio.Shaded.King.Tests;

public sealed class KingModelSourceTests : IDisposable
{
    private readonly string _mod = Path.Combine(Path.GetTempPath(), "king-source-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void AModelIsNamedAnewForEachModAndEachStateOfOne()
    {
        byte[] model = [1, 2, 3];
        string path = Path.Combine(_mod, "Model", "Rock.sbfres");
        string alone = KingModelSource.NameOf(path, model, null);
        string modded = KingModelSource.NameOf(path, model, _mod);
        Assert.NotEqual(alone, modded);
        Assert.NotEqual(modded, KingModelSource.NameOf(path, model, _mod + "-other"));

        string pack = Path.Combine(_mod, "Pack", "TitleBG.pack");
        Directory.CreateDirectory(Path.GetDirectoryName(pack)!);
        File.WriteAllBytes(pack, [1]);
        string packed = KingModelSource.NameOf(path, model, _mod);
        Assert.NotEqual(modded, packed);
        Assert.Equal(packed, KingModelSource.NameOf(path, model, _mod));

        File.WriteAllBytes(pack, [1, 2]);
        string saved = KingModelSource.NameOf(path, model, _mod);
        Assert.NotEqual(packed, saved);

        string actor = Path.Combine(_mod, "Pack", "Actor", "Rock.pack.zs");
        Directory.CreateDirectory(Path.GetDirectoryName(actor)!);
        File.WriteAllBytes(actor, [1]);
        Assert.NotEqual(saved, KingModelSource.NameOf(path, model, _mod));
        Assert.StartsWith("Rock-", packed);
    }

    public void Dispose()
    {
        if (Directory.Exists(_mod)) Directory.Delete(_mod, true);
    }
}
