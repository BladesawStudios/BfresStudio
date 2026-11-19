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

        // Added and given to the first object in one edit: the object draws with it, and one undo takes both back.
        int count = document.Models[0].Materials.Count;
        ModelDocument assigned = editor.Apply(document, new Batch("Add Material", [new AddMaterial(0, catalogue.FileOf(entry), entry.Key, "Mt_Added_Test"), new SetShapeMaterial(0, 0, count)]));
        Assert.Equal(count, assigned.Models[0].Shapes[0].MaterialIndex);
        Assert.Equal(count, BfresImporter.Read(editor.Write(), "x.bfres").Models[0].Shapes[0].MaterialIndex);
        editor.Undo();
        Assert.Equal(before, editor.Write());

        // A material that reads attributes the object lacks and the studio can make: they are added with it, written, and one undo takes them away again.
        ShapeData shape = document.Models[0].Shapes[0];
        Func<MaterialEntry, bool> fits = e => catalogue.Kinds[e.Kind] is { } k && SkinFit.Target(k.SkinCounts.Keys, shape.SkinCount) is not null
            && VertexAttributes.Satisfied(k.Attributes, shape.Attributes) && VertexAttributes.Missing(k.Attributes, shape.Attributes).Count > 0;
        // A tangent is the attribute that is made from the object's own data, so one that needs it is tried first.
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

    // A Tears of the Kingdom model in the mesh codec opens and, edited, is written back as a mesh-codec file that opens again (when its mesh section allows it).
    [Fact]
    public void AMeshCodecModelOpensAndIsSavedBackAsOne()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        string? model = Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.mc").FirstOrDefault(f => !f.Contains(".anim.") && McSharp.McEncoder.FindFmshOffset(File.ReadAllBytes(f)) >= 0);
        if (model is null) return;
        ModelDocument document;
        // Switch 2 has a few .mc files in a newer codec version than the reader knows.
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
