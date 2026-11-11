namespace BfresStudio.Import.Tests;

public sealed class MaterialCatalogueTests
{
    // Reads the game's real models, so it runs only when BFRESSTUDIO_ROMFS names a romfs folder (and Model/*.bfres.zs is there).
    [Fact]
    public void TheGamesMaterialsAreCataloguedAndOneCanBeAddedToAModel()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        MaterialCatalogue catalogue = MaterialCatalogueBuilder.Build(romfs, null);
        Assert.NotEmpty(catalogue.Kinds);
        MaterialKind kind = catalogue.Kinds.OrderByDescending(k => k.Uses).First();
        Assert.True(File.Exists(Path.Combine(romfs, kind.ExampleFile)));

        string model = Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.zs").First(f => !f.Contains(".anim."));
        ModelDocument document = BfresImporter.Load(model, [romfs]);
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        ModelDocument added = editor.Apply(document, new AddMaterial(0, kind, "Mt_Added_Test"));
        Assert.Equal(document.Models[0].Materials.Count + 1, added.Models[0].Materials.Count);
        Assert.Equal(kind.ShadingModel, added.Models[0].Materials[^1].ShadingModel);
        ModelDocument reread = BfresImporter.Read(editor.Write(), "x.bfres");
        Assert.Equal("Mt_Added_Test", reread.Models[0].Materials[^1].Name);
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }
}
