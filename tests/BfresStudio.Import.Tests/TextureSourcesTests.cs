namespace BfresStudio.Import.Tests;

public sealed class TextureSourcesTests
{
    // Reads a real Breath of the Wild model, so it runs only when BFRESSTUDIO_BOTW_ROMFS names that game's romfs folder.
    [Fact]
    public void ANumberedModelFindsTheTexturesItSharesWithItsNumberedNeighbours()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_BOTW_ROMFS");
        string model = romfs is null ? "" : Path.Combine(romfs, "Model", "FldObj_AkkareFort_A-01.sbfres");
        if (!File.Exists(model)) return;
        ModelDocument document = BfresImporter.Load(model, [romfs!]);
        Assert.Contains(document.Textures, t => t.Name == "CmnTex_Rock_TempleOfTime_Wall_B_Nrm");
    }

    [Fact]
    public void ATextureNoFileHoldsIsNotFound()
    {
        string romfs = Path.Combine(Path.GetTempPath(), "textures-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(romfs, "Model"));
        try
        {
            using TextureSources sources = new(Path.Combine(romfs, "Model", "House-01.sbfres"), romfs, []);
            Assert.Null(sources.Find("House_Alb"));
        }
        finally { Directory.Delete(romfs, true); }
    }
}
