namespace BfresStudio.Shaded.King.Tests;

public sealed class KingModelSourceTests : IDisposable
{
    private readonly string _mod = Path.Combine(Path.GetTempPath(), "king-source-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void AModelIsPreparedAgainWhenItsModsTexturesAreSaved()
    {
        byte[] model = [1, 2, 3];
        string path = Path.Combine(_mod, "Model", "Rock.sbfres");
        string alone = KingModelSource.NameOf(path, model, null);
        Assert.Equal(alone, KingModelSource.NameOf(path, model, _mod));

        string pack = Path.Combine(_mod, "Pack", "TitleBG.pack");
        Directory.CreateDirectory(Path.GetDirectoryName(pack)!);
        File.WriteAllBytes(pack, [1]);
        string packed = KingModelSource.NameOf(path, model, _mod);
        Assert.NotEqual(alone, packed);
        Assert.Equal(packed, KingModelSource.NameOf(path, model, _mod));

        File.WriteAllBytes(pack, [1, 2]);
        Assert.NotEqual(packed, KingModelSource.NameOf(path, model, _mod));
        Assert.StartsWith("Rock-", packed);
    }

    public void Dispose()
    {
        if (Directory.Exists(_mod)) Directory.Delete(_mod, true);
    }
}
