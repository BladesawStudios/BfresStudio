using BfresSharp;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;

namespace BfresStudio.Import.Tests;

// Reads TotK models (mesh section included), writes them back and compares every vertex stream and index buffer byte for byte.
public sealed class VertexRoundTripTests
{
    [Fact]
    public void AWrittenModelKeepsItsVertexData()
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        List<string> bad = [];
        int checkedFiles = 0;
        foreach (string path in Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.mc").Where(f => !f.Contains(".anim.")).Take(60))
        {
            byte[] plain = ModelFiles.UnpackMc(File.ReadAllBytes(path), path);
            ResFile before = BfresFile.Read(plain), after = BfresFile.Read(BfresFile.Write(before));
            checkedFiles++;
            foreach (ResModel model in before.Models.Values)
            {
                ResModel other = after.Models[model.Name];
                for (int b = 0; b < model.VertexBuffers.Count; b++)
                    for (int s = 0; s < model.VertexBuffers[b].Streams.Count; s++)
                        if (!model.VertexBuffers[b].Streams[s].Data.Span.SequenceEqual(other.VertexBuffers[b].Streams[s].Data.Span)) bad.Add($"{Path.GetFileName(path)} vb{b} stream{s}");
                int i = 0;
                foreach (Shape shape in model.Shapes.Values)
                {
                    Shape twin = other.Shapes.Values[i++];
                    for (int m = 0; m < shape.Meshes.Count; m++)
                        if (!shape.Meshes[m].IndexData.Span.SequenceEqual(twin.Meshes[m].IndexData.Span)) bad.Add($"{Path.GetFileName(path)} {shape.Name} mesh{m} indices");
                }
            }
        }

        Assert.True(checkedFiles > 0);
        Assert.Empty(bad);
    }
}
