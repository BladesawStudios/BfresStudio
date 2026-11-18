using System.Numerics;
using BfresStudio.Fbx;

namespace BfresStudio.Import.Tests;

// A TotK model exported to FBX and imported back over itself must keep every shape's vertices where they were.
public sealed class FbxTotkRoundTripTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExportedAndReimportedShapesKeepTheirVertices(bool skeleton)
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
            ImportedModel imported = FbxImporter.Read(FbxExporter.Write(document, 0, new FbxExportOptions(skeleton)), "x");
            int[] meshes = [.. Enumerable.Range(0, imported.Meshes.Count)];
            ModelEdit edit = FbxImport.ToReplaceObjectsEdit(original, 0, imported, meshes, FbxImport.GuessMaterials(original, imported), skeleton, 0);
            ModelDocument after = document.Editor!.Apply(document, edit);
            ModelDocument reloaded = BfresImporter.Read(document.Editor!.Write(), "x.bfres");
            done++;
            foreach (ShapeData shape in original.Shapes)
            {
                ShapeData? twin = reloaded.Models[0].Shapes.FirstOrDefault(s => s.Name == shape.Name);
                if (twin is null) { bad.Add($"{Path.GetFileName(path)} {shape.Name} missing"); continue; }
                // Welding may renumber the vertices, so compare what they draw: every triangle, as its corners' positions, must exist in the original.
                string Key(ShapeData d, uint i) => $"{(MathF.Round(d.Positions[i * 3], 3) + 0f)},{(MathF.Round(d.Positions[i * 3 + 1], 3) + 0f)},{(MathF.Round(d.Positions[i * 3 + 2], 3) + 0f)}";
                HashSet<string> triangles = [];
                for (int t = 0; t + 2 < shape.Indices.Length; t += 3) triangles.Add(string.Join("|", new[] { Key(shape, shape.Indices[t]), Key(shape, shape.Indices[t + 1]), Key(shape, shape.Indices[t + 2]) }.Order()));
                int missing = 0, total = 0;
                for (int t = 0; t + 2 < twin.Indices.Length; t += 3, total++)
                    if (!triangles.Contains(string.Join("|", new[] { Key(twin, twin.Indices[t]), Key(twin, twin.Indices[t + 1]), Key(twin, twin.Indices[t + 2]) }.Order()))) missing++;
                if (missing > 0 || total != shape.Indices.Length / 3) bad.Add($"{Path.GetFileName(path)} {shape.Name}: {shape.Indices.Length / 3} triangles -> {total}, {missing} not where they were; first {Key(shape, 0)} -> {Key(twin, 0)}; skin {shape.Skin?.Influences}->{twin.Skin?.Influences}; bones {string.Join(',', shape.Skin?.Bones.Take(4) ?? [])} -> {string.Join(',', twin.Skin?.Bones.Take(4) ?? [])}");
            }
        }

        Assert.True(done > 0);
        File.WriteAllLines(Path.Combine(Path.GetTempPath(), $"fbxtotk_{skeleton}.txt"), bad);
        Assert.Empty(bad.Take(15));
    }
}
