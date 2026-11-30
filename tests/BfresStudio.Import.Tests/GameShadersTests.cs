namespace BfresStudio.Import.Tests;

public sealed class GameShadersTests
{
    [Fact]
    public void WithoutARomfsTheShaderSettingsSayWhyTheyCannotChange()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        MaterialShaders shaders = new GameShaders(() => []).Of(document, document.Models[0].Materials[0]);
        Assert.Contains("romfs", shaders.Note);
    }

    // Every change offered for a game's materials is made, leaves the game a program for the material, and is undone to the same bytes; needs BFRESSTUDIO_ROMFS or BFRESSTUDIO_OOT_ROMFS.
    [Theory]
    [InlineData("BFRESSTUDIO_ROMFS")]
    [InlineData("BFRESSTUDIO_OOT_ROMFS")]
    public void EveryOfferedShaderChangeLeavesAProgramAndUndoes(string variable)
    {
        string? romfs = Environment.GetEnvironmentVariable(variable);
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        GameShaders shaders = new(() => [romfs]);
        int changes = 0, files = 0;
        foreach (string path in Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.*").Where(f => !f.Contains(".anim.") && (f.EndsWith(".zs") || f.EndsWith(".mc"))).Order().Take(200))
        {
            ModelDocument document;
            try { document = BfresImporter.Load(path, [romfs]); }
            catch (Exception e) when (e is InvalidDataException or IOException) { continue; }
            if (document.Models.Count == 0 || document.Models[0].Materials.Count == 0) continue;
            IModelEditor editor = document.Editor!;
            byte[] before = editor.Write();
            foreach (ShaderAlternative alternative in shaders.Of(document, document.Models[0].Materials[0]).Settings.SelectMany(s => s.Alternatives))
            {
                ModelDocument changed = editor.Apply(document, new SetShaderSettings(0, 0, alternative.Changes));
                Assert.Null(shaders.Of(changed, changed.Models[0].Materials[0]).Note);
                editor.Undo();
                changes++;
            }

            Assert.Equal(before, editor.Write());
            if (++files == 10) break;
        }

        Assert.True(changes > 0);
    }
}
