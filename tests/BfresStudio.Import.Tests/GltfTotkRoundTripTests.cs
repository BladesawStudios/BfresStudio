using System.Numerics;

namespace BfresStudio.Import.Tests;

// A TotK model exported to glTF and imported back over itself must keep every shape's vertices where they were.
public sealed class GltfTotkRoundTripTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExportedAndReimportedShapesKeepTheirVertices(bool bound)
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        List<string> bad = [];
        int done = 0;
        foreach (string path in Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.mc").Where(f => !f.Contains(".anim.")).Take(25))
        {
            ModelDocument document;
            try { document = BfresImporter.Load(path, [romfs]); }
            catch (InvalidDataException) { continue; }
            ModelData original = document.Models[0];
            if (original.Shapes.Count == 0 || original.Skeleton.Count == 0) continue;
            ImportedModel imported = GltfModelTests.RoundTrip(document);
            int[] meshes = [.. Enumerable.Range(0, imported.Meshes.Count)];
            ModelEdit edit = ModelImport.ToReplaceObjectsEdit(original, 0, imported, meshes, ModelImport.GuessMaterials(original, imported), bound, 0);
            document.Editor!.Apply(document, edit);
            ModelDocument reloaded = BfresImporter.Read(document.Editor!.Write(), "x.bfres");
            done++;
            foreach (ShapeData shape in original.Shapes)
            {
                ShapeData? twin = reloaded.Models[0].Shapes.FirstOrDefault(s => s.Name == shape.Name);
                if (twin is null || twin.Indices.Length != shape.Indices.Length) { bad.Add($"{Path.GetFileName(path)} {shape.Name}: {shape.Indices.Length / 3} triangles -> {twin?.Indices.Length / 3}"); continue; }
                // The vertices may be numbered anew, so the triangles are compared corner by corner.
                static Vector3 At(ShapeData d, uint i) => new(d.Positions[i * 3], d.Positions[i * 3 + 1], d.Positions[i * 3 + 2]);
                float off = shape.Indices.Select((v, i) => Vector3.Distance(At(shape, v), At(twin, twin.Indices[i]))).DefaultIfEmpty().Max();
                if (off > 1e-4f) bad.Add($"{Path.GetFileName(path)} {shape.Name}: a corner is {off} from where it was");
            }
        }

        Assert.True(done > 0);
        Assert.True(bad.Count == 0, string.Join(Environment.NewLine, bad.Take(15)));
    }
}
