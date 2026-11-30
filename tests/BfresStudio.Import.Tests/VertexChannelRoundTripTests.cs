using BfresSharp;
using BfresSharp.Gx2;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;

namespace BfresStudio.Import.Tests;

public sealed class VertexChannelRoundTripTests
{
    private static readonly float[] Colours = [2.5f, 0.25f, -0.5f, 0.5f, 0, 1, 0, 1, 0.1f, 0.2f, 0.3f, 0.4f], Second = [3, -2, 0.5f, 0.25f, 1, 1], Light = [0.1f, 0.9f, 0.2f, 0.8f, 0.3f, 0.7f];

    // The synthetic triangle with two colour sets, further coordinates of two kinds and bitangents.
    private static byte[] Painted()
    {
        ResFile file = BfresFile.Read(BfresImporterTests.Triangle(default));
        VertexBuffer buffer = file.Models.Values[0].VertexBuffers[0];
        void Add(string name, GX2AttribFormat format, int stride, byte[] data)
        {
            buffer.Attributes.Add(name, new VertexAttrib { Name = name, Format = format, Offset = 0, BufferIndex = (ushort)buffer.Streams.Count });
            buffer.Streams.Add(new VertexStream { Stride = (ushort)stride, Data = data });
        }

        Add("_c0", GX2AttribFormat.Format_32_32_32_32_Single, 16, ChannelStreams.Floats(Colours));
        Add("_c1", GX2AttribFormat.Format_8_8_8_8_UNorm, 4, [.. Enumerable.Range(0, 12).Select(i => (byte)(i * 20))]);
        Add("_u1", GX2AttribFormat.Format_32_32_Single, 8, ChannelStreams.Floats(Second));
        Add("bake", GX2AttribFormat.Format_32_32_Single, 8, ChannelStreams.Floats(Light));
        Add("_b0", GX2AttribFormat.Format_32_32_32_32_Single, 16, new byte[48]);
        return BfresFile.Write(file);
    }

    [Fact]
    public void AnObjectMadeAnewKeepsItsColoursAndCoordinates()
    {
        ModelDocument document = BfresImporter.Read(Painted(), "m.bfres");
        ShapeData was = document.Models[0].Shapes[0];
        ImportedModel back = GltfModelTests.RoundTrip(document);
        Assert.Equal((3, 2), (back.Meshes[0].Uvs.Length, back.Meshes[0].Colors.Length));
        // Without a match every object is made anew.
        document.Editor!.Apply(document, ModelImport.ToReplaceObjectsEdit(document.Models[0], 0, back, [0], [0], true, 0));
        ShapeData now = BfresImporter.Read(document.Editor.Write(), "m.bfres").Models[0].Shapes[0];
        Assert.Equal(["_c0", "_c1", "_u1", "bake"], now.Channels!.Select(c => c.Name));
        Assert.All(was.Channels!, channel => Assert.Equal(channel.Values, now.Channels!.Single(c => c.Name == channel.Name).Values));
        Assert.Contains("_b0", now.Attributes);
    }

    [Fact]
    public void TheSameFileImportedOverItsModelChangesNothing()
    {
        byte[] bytes = Painted();
        ModelDocument document = BfresImporter.Read(bytes, "m.bfres");
        byte[] before = document.Editor!.Write();
        ImportedModel back = GltfModelTests.RoundTrip(document);
        ImportMatch match = ImportMatch.Of(document.Models[0], ModelSources.Exported(document, 0), back);
        Assert.Empty(ModelImport.ToReplaceObjectsEdit(document.Models[0], 0, back, [0], [0], true, 0, match).Edits);
        Assert.Equal(before, document.Editor.Write());
    }
}
