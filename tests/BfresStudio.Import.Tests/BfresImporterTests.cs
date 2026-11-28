using System.Numerics;
using BfresSharp;
using BfresSharp.Container;
using BfresSharp.Gx2;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Model.Skeleton;
using BntxSharp;

namespace BfresStudio.Import.Tests;

/// <summary>Builds small model files in code, writes them with BfresSharp and reads them through the importer, so no game files are needed.</summary>
public sealed class BfresImporterTests
{
    internal static byte[] Triangle(Vector3 bonePosition, byte skinCount = 0)
    {
        var file = new ResFile
        {
            Name = "synthetic",
            Platform = BfresPlatform.Switch,
            Version = new BfresVersion(BfresPlatform.Switch, 0x00050003),
            DataAlignment = 0x2000,
            Alignment = 0x0C,
            TargetAddressSize = 0x40,
        };
        var model = new ResModel { Name = "tri" };
        model.Skeleton.Bones.Add("root", new Bone { Name = "root", Position = bonePosition });

        float[] positions = [0, 0, 0, 1, 0, 0, 0, 1, 0];
        float[] normals = [0, 0, 1, 0, 0, 1, 0, 0, 1];
        byte[] vertices = new byte[3 * 24];
        for (int v = 0; v < 3; v++)
        {
            Buffer.BlockCopy(positions, v * 12, vertices, v * 24, 12);
            Buffer.BlockCopy(normals, v * 12, vertices, v * 24 + 12, 12);
        }

        var buffer = new VertexBuffer { VertexCount = 3, VertexSkinCount = skinCount };
        buffer.Attributes.Add("_p0", new VertexAttrib { Name = "_p0", Format = GX2AttribFormat.Format_32_32_32_Single, Offset = 0, BufferIndex = 0 });
        buffer.Attributes.Add("_n0", new VertexAttrib { Name = "_n0", Format = GX2AttribFormat.Format_32_32_32_Single, Offset = 12, BufferIndex = 0 });
        buffer.Streams.Add(new VertexStream { Stride = 24, Data = vertices });
        model.VertexBuffers.Add(buffer);

        var mesh = new Mesh { PrimitiveType = GX2PrimitiveType.Triangles, IndexFormat = IndexFormat.UInt16, IndexData = new byte[] { 0, 0, 1, 0, 2, 0 } };
        model.Shapes.Add("tri_shape", new Shape { Name = "tri_shape", VertexSkinCount = skinCount, Meshes = [mesh] });
        model.Materials.Add("mat", new BfresSharp.Model.Material.Material { Name = "mat", TextureRefs = ["albedo"] });
        file.Models.Add("tri", model);
        return BfresFile.Write(file);
    }

    [Fact]
    public void AModelReadsBackWithItsShapeAndMaterial()
    {
        ModelDocument document = BfresImporter.Read(Triangle(Vector3.Zero), "C:/x/tri.bfres");
        Assert.Equal("Switch", document.Platform);
        ModelData model = Assert.Single(document.Models);
        ShapeData shape = Assert.Single(model.Shapes);
        Assert.Equal("tri_shape", shape.Name);
        Assert.Equal(3, shape.VertexCount);
        Assert.Equal<uint>([0, 1, 2], shape.Indices);
        Assert.Equal("mat", Assert.Single(model.Materials).Name);
        Assert.Equal("albedo", model.Materials[0].Textures[0].Texture);
    }

    [Fact]
    public void ATriangleCoversItsBounds()
    {
        ShapeData shape = BfresImporter.Read(Triangle(Vector3.Zero), "t.bfres").Models[0].Shapes[0];
        Assert.Equal(Vector3.Zero, shape.Min);
        Assert.Equal(new Vector3(1, 1, 0), shape.Max);
    }

    [Fact]
    public void AShapeWithoutSkinningIsMovedByItsBone()
    {
        ShapeData shape = BfresImporter.Read(Triangle(new Vector3(5, 0, 0)), "t.bfres").Models[0].Shapes[0];
        Assert.Equal(new Vector3(5, 0, 0), shape.Min);
        Assert.Equal(new Vector3(6, 1, 0), shape.Max);
    }

    [Fact]
    public void ASmoothlySkinnedShapeKeepsItsModelSpacePositions()
    {
        ShapeData shape = BfresImporter.Read(Triangle(new Vector3(5, 0, 0), skinCount: 4), "t.bfres").Models[0].Shapes[0];
        Assert.Equal(Vector3.Zero, shape.Min);
    }

    [Fact]
    public void NormalsStayUnitLength()
    {
        ShapeData shape = BfresImporter.Read(Triangle(new Vector3(5, 0, 0)), "t.bfres").Models[0].Shapes[0];
        Assert.Equal(1f, new Vector3(shape.Normals[0], shape.Normals[1], shape.Normals[2]).Length(), 3);
    }

    [Fact]
    public void BytesThatAreNotAModelFileAreRejectedWithAReadableMessage()
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => BfresImporter.Read([1, 2, 3, 4, 5, 6, 7, 8], "C:/x/junk.bfres"));
        Assert.Contains("junk.bfres", error.Message);
    }

    [Fact]
    public void AWiiUFileIsRefusedForNow()
    {
        var file = new ResFile { Name = "u", Platform = BfresPlatform.WiiU, Version = new BfresVersion(BfresPlatform.WiiU, 0x03040003), DataAlignment = 0x2000, Alignment = 0x0C, TargetAddressSize = 0x40 };
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => BfresImporter.Read(BfresFile.Write(file), "u.bfres"));
        Assert.Contains("Wii U", error.Message);
    }

    // A quad with uvs whose material names a 64x64 texture embedded in the file: red grows to the right, green grows down the rows.
    internal static byte[] TexturedQuad(string textureName = "checker")
    {
        var file = new ResFile
        {
            Name = "synthetic",
            Platform = BfresPlatform.Switch,
            Version = new BfresVersion(BfresPlatform.Switch, 0x00050003),
            DataAlignment = 0x2000,
            Alignment = 0x0C,
            TargetAddressSize = 0x40,
        };
        var model = new ResModel { Name = "quad" };
        model.Skeleton.Bones.Add("root", new Bone { Name = "root" });
        float[] vertex = [0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 1, 1, 0, 1, 1, 0, 0, 1, 1, 1, 1, 0, 1, 0, 0, 0, 1, 0, 1];
        var buffer = new VertexBuffer { VertexCount = 4 };
        buffer.Attributes.Add("_p0", new VertexAttrib { Name = "_p0", Format = GX2AttribFormat.Format_32_32_32_Single, Offset = 0, BufferIndex = 0 });
        buffer.Attributes.Add("_n0", new VertexAttrib { Name = "_n0", Format = GX2AttribFormat.Format_32_32_32_Single, Offset = 12, BufferIndex = 0 });
        buffer.Attributes.Add("_u0", new VertexAttrib { Name = "_u0", Format = GX2AttribFormat.Format_32_32_Single, Offset = 24, BufferIndex = 0 });
        byte[] bytes = new byte[vertex.Length * 4];
        Buffer.BlockCopy(vertex, 0, bytes, 0, bytes.Length);
        buffer.Streams.Add(new VertexStream { Stride = 32, Data = bytes });
        model.VertexBuffers.Add(buffer);
        var mesh = new Mesh { PrimitiveType = GX2PrimitiveType.Triangles, IndexFormat = IndexFormat.UInt16, IndexData = new byte[] { 0, 0, 1, 0, 2, 0, 0, 0, 2, 0, 3, 0 } };
        model.Shapes.Add("quad_shape", new Shape { Name = "quad_shape", Meshes = [mesh] });
        var material = new BfresSharp.Model.Material.Material { Name = "mat", TextureRefs = [textureName] };
        material.Samplers.Add("_a0", new BfresSharp.Model.Material.Sampler());
        model.Materials.Add("mat", material);
        file.Models.Add("quad", model);

        file.ExternalFiles.Add("textures.bntx", new ExternalFile { Data = Checker("checker") });
        return BfresFile.Write(file);
    }

    // A texture file holding that picture under a name.
    private static byte[] Checker(string name)
    {
        var bntx = new BntxFile();
        var texture = new BntxTexture { Name = name, Width = 64, Height = 64, Format = SurfaceFormat.R8_G8_B8_A8_UNORM, MipOffsets = { 0 } };
        texture.Data = new byte[texture.MipTiledSize(0)];
        byte[] linear = new byte[64 * 64 * 4];
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++) (linear[(y * 64 + x) * 4], linear[(y * 64 + x) * 4 + 1], linear[(y * 64 + x) * 4 + 3]) = ((byte)(x * 4), (byte)(y * 4), 255);
        texture.SetDeswizzledData(linear);
        bntx.Textures.Add(texture);
        return bntx.Save();
    }

    // Ocarina of Time drops the files of near-identical textures and keeps one to stand for them.
    [Fact]
    public void ATextureFileUnderAStandInsNameIsListedByTheNameAskedFor()
    {
        ModelDocument document = BfresImporter.Read(TexturedQuad("absent"), "q.bfres", name => name == "absent" ? Checker("standIn") : null);
        Assert.Contains(document.Images!, i => i.Name == "absent");
        Assert.True(Assert.Single(document.Textures, i => i.Name == "absent").Shared);
        Assert.DoesNotContain(document.Textures, i => i.Name == "standIn");
    }

    [Fact]
    public void EveryEmbeddedTextureIsDecodedForTheTexturesTab()
    {
        ModelDocument document = BfresImporter.Read(TexturedQuad(), "q.bfres");
        TextureInfo info = Assert.Single(document.Textures);
        Assert.Equal((64, 64), (info.Width, info.Height));
        TextureImage image = Assert.Single(document.Images!);
        Assert.Equal("checker", image.Name);
        Assert.Equal(PixelEncoding.Rgba8, image.Encoding);
        byte[] top = image.Levels[0];
        Assert.Equal((byte)(5 * 4), top[5 * 4]);
        Assert.Equal((byte)(2 * 4), top[(2 * 64) * 4 + 1]);
    }

    [Fact]
    public void AMaterialNamingAMissingTextureStillImports()
    {
        ModelDocument document = BfresImporter.Read(TexturedQuad("absent"), "q.bfres");
        Assert.DoesNotContain(document.Images!, i => i.Name == "absent");
        Assert.Equal(4, document.Models[0].Shapes[0].Uvs.Length / 2);
    }
}
