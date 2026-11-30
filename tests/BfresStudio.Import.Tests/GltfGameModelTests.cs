namespace BfresStudio.Import.Tests;

public sealed class GltfGameModelTests
{
    // A real skinned model of the game goes out as glTF and comes back in as new objects bound to its own bones; needs BFRESSTUDIO_ROMFS.
    [Fact]
    public void AGameModelRoundTripsThroughGltfAsNewSkinnedObjects()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        ModelDocument? document = null;
        foreach (string path in Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.*").Where(f => !f.Contains(".anim.") && (f.EndsWith(".zs") || f.EndsWith(".mc"))).Take(300))
        {
            try
            {
                ModelDocument candidate = BfresImporter.Load(path, [romfs]);
                if (candidate.Models.Count > 0 && candidate.Models[0].Shapes.Any(s => s.Skin is { Influences: >= 2 }) && candidate.Models[0].Skeleton.Count > 4) { document = candidate; break; }
            }
            catch (Exception e) when (e is InvalidDataException or IOException) { }
        }

        if (document is null) Assert.Fail("none");
        ModelData model = document.Models[0];
        ImportedModel imported = GltfModelTests.RoundTrip(document);
        Assert.Equal(model.Skeleton.Count, imported.Bones.Count);
        Assert.Empty(ModelImport.UnmatchedBones(model, imported));
        int[] meshes = [.. Enumerable.Range(0, imported.Meshes.Count)];
        AddShapes edit = ModelImport.ToEdit(model, 0, imported, meshes, ModelImport.GuessMaterials(model, imported), true, 0);
        ModelDocument added = document.Editor!.Apply(document, edit);
        Assert.Equal(model.Shapes.Count + meshes.Length, added.Models[0].Shapes.Count);
        ModelDocument back = BfresImporter.Read(document.Editor.Write(), "again.bfres");
        Assert.Equal(added.Models[0].Shapes.Count, back.Models[0].Shapes.Count);
        // The first copy of a skinned object is where the original is.
        ShapeData original = model.Shapes.First(s => s.Skin is { Influences: >= 2 }), copy = back.Models[0].Shapes.Skip(model.Shapes.Count).First(s => s.Name.StartsWith(original.Name));
        Assert.Equal(original.Min.X, copy.Min.X, 2);
        Assert.Equal(original.Max.Y, copy.Max.Y, 2);
    }
}
