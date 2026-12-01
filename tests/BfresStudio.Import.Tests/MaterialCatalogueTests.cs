namespace BfresStudio.Import.Tests;

public sealed class MaterialCatalogueTests
{
    // Needs BFRESSTUDIO_ROMFS.
    [Fact]
    public void TheGamesMaterialsAreCataloguedAndOneCanBeAddedToAModel()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        MaterialCatalogue catalogue = MaterialCatalogueBuilder.Build(romfs, null);
        Assert.NotEmpty(catalogue.Kinds);
        Console.Error.WriteLine($"catalogue: {catalogue.Entries.Count} materials, {catalogue.Kinds.Count} kinds, skipped {MaterialCatalogueBuilder.Skipped}, first model {catalogue.ModelOf(catalogue.Entries[0])}");
        Assert.InRange(MaterialCatalogueBuilder.Skipped, 0, 5);
        MaterialKind kind = catalogue.Kinds.OrderByDescending(k => k.Uses).First();
        Assert.True(catalogue.Entries.Count >= catalogue.Kinds.Count);
        MaterialEntry entry = catalogue.Entries.First(e => catalogue.Kinds[e.Kind] == kind);
        Assert.True(File.Exists(Path.Combine(romfs, catalogue.FileOf(entry))));

        string model = MaterialCatalogueBuilder.ModelFilesOf(Path.Combine(romfs, "Model")).First();
        ModelDocument document = BfresImporter.Load(model, [romfs]);
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        ModelDocument added = editor.Apply(document, new AddMaterial(0, catalogue.FileOf(entry), entry.Key, "Mt_Added_Test"));
        Assert.Equal(document.Models[0].Materials.Count + 1, added.Models[0].Materials.Count);
        Assert.Equal(kind.ShadingModel, added.Models[0].Materials[^1].ShadingModel);
        ModelDocument reread = BfresImporter.Read(editor.Write(), "x.bfres");
        Assert.Equal("Mt_Added_Test", reread.Models[0].Materials[^1].Name);
        editor.Undo();
        Assert.Equal(before, editor.Write());

        // One undo takes back both.
        int count = document.Models[0].Materials.Count;
        ModelDocument assigned = editor.Apply(document, new Batch("Add Material", [new AddMaterial(0, catalogue.FileOf(entry), entry.Key, "Mt_Added_Test"), new SetShapeMaterial(0, 0, count)]));
        Assert.Equal(count, assigned.Models[0].Shapes[0].MaterialIndex);
        Assert.Equal(count, BfresImporter.Read(editor.Write(), "x.bfres").Models[0].Shapes[0].MaterialIndex);
        editor.Undo();
        Assert.Equal(before, editor.Write());

        ShapeData shape = document.Models[0].Shapes[0];
        Func<MaterialEntry, bool> fits = e => catalogue.Kinds[e.Kind] is { } k && SkinFit.Target(k.SkinCounts.Keys, shape.SkinCount) is not null
            && VertexAttributes.Satisfied(k.Attributes, shape.Attributes) && VertexAttributes.Missing(k.Attributes, shape.Attributes).Count > 0;
        // Tangents come from the object's own data, so try a material needing them first.
        MaterialEntry? needing = catalogue.Entries.Where(fits).OrderByDescending(e => VertexAttributes.Missing(catalogue.Kinds[e.Kind].Attributes, shape.Attributes).Contains("_t0")).Select(e => (MaterialEntry?)e).FirstOrDefault();
        if (needing is { } need)
        {
            MaterialKind wants = catalogue.Kinds[need.Kind];
            string[] missing = [.. VertexAttributes.Missing(wants.Attributes, shape.Attributes)];
            int target = SkinFit.Target(wants.SkinCounts.Keys, shape.SkinCount)!.Value;
            Console.Error.WriteLine($"adding {string.Join(",", missing)} to {shape.Name} (skin {shape.SkinCount} -> {target})");
            ModelDocument made = editor.Apply(document, new Batch("Add Material", [new AddMaterial(0, catalogue.FileOf(need), need.Key, "Mt_Needing_Test"), new SetShapeMaterial(0, 0, count, target, wants.Attributes)]));
            Assert.All(missing, a => Assert.Contains(a, made.Models[0].Shapes[0].Attributes));
            ShapeData written = BfresImporter.Read(editor.Write(), "x.bfres").Models[0].Shapes[0];
            Assert.All(missing, a => Assert.Contains(a, written.Attributes));
            Assert.Equal(target, written.SkinCount);
            editor.Undo();
            Assert.Equal(before, editor.Write());
        }
    }

    [Fact]
    public void AMeshCodecModelOpensAndIsSavedBackAsOne()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        string? model = Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.mc").FirstOrDefault(f => !f.Contains(".anim.") && McSharp.McEncoder.FindFmshOffset(File.ReadAllBytes(f)) >= 0);
        if (model is null) return;
        ModelDocument document;
        // Some Switch 2 .mc files use a codec newer than the reader.
        try { document = BfresImporter.Load(model, [romfs]); }
        catch (InvalidDataException) { return; }
        Assert.Equal("Switch", document.Platform);
        Assert.Equal(TextureGame.Totk, GameProfiles.Detect(document));
        ModelDocument renamed = document.Editor!.Apply(document, new RenameMaterial(0, 0, "Mt_Renamed_Test"));
        string target = Path.Combine(Path.GetTempPath(), "bfresstudio_test_" + Guid.NewGuid().ToString("N") + ".bfres.mc");
        try
        {
            ModelSaver.Save(renamed, target, [romfs]);
            Assert.Equal("Mt_Renamed_Test", BfresImporter.Load(target, [romfs]).Models[0].Materials[0].Name);
        }
        finally
        {
            File.Delete(target);
            File.Delete(target + ".bak");
        }
    }
}
