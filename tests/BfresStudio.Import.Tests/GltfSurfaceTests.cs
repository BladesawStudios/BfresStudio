using System.Numerics;
using System.Text.Json.Nodes;

namespace BfresStudio.Import.Tests;

public sealed class GltfSurfaceTests
{
    private static JsonObject Write(Surface surface, out GltfSurfaceSlots slots)
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");
        slots = new GltfSurfaceSlots(new GltfPictures(new GltfBuilder(), document));
        JsonObject pbr = [], material = new() { ["pbrMetallicRoughness"] = pbr };
        slots.Write(material, pbr, surface);
        return material;
    }

    [Fact]
    public void AColourTextureAndTheGamesValuesFillTheMaterial()
    {
        Surface surface = new(new SurfaceMap("checker", 0, 1), new SurfaceMap("checker"), null, null, null) { RoughnessValue = 0.4f, MetalValue = 1f, Colour = new Vector3(0.5f, 1f, 1f) };
        JsonObject material = Write(surface, out _);
        JsonObject pbr = material["pbrMetallicRoughness"]!.AsObject();
        Assert.Equal(1, (int)pbr["baseColorTexture"]!["texCoord"]!);
        Assert.Equal(0.4f, (float)pbr["roughnessFactor"]!);
        Assert.Equal(1f, (float)pbr["metallicFactor"]!);
        Assert.Equal(0.5f, (float)pbr["baseColorFactor"]![0]!);
        Assert.NotNull(material["normalTexture"]);
        Assert.Null(material["emissiveTexture"]);
    }

    [Fact]
    public void AnOcclusionMapIsUsedOnlyWhereItIsReadFromRed()
    {
        Assert.NotNull(Write(new Surface(null, null, null, null, null) { Occlusion = new SurfaceMap("checker", 0) }, out _)["occlusionTexture"]);
        Assert.Null(Write(new Surface(null, null, null, null, null) { Occlusion = new SurfaceMap("checker", 1) }, out _)["occlusionTexture"]);
    }

    [Fact]
    public void AGlowBrighterThanOneBecomesAFactorOverAStrength()
    {
        JsonObject material = Write(new Surface(null, null, null, null, null, new SurfaceGlow(new SurfaceMap("checker"), new Vector3(4f, 2f, 0f))), out GltfSurfaceSlots slots);
        Assert.Equal(1f, (float)material["emissiveFactor"]![0]!);
        Assert.Equal(0.5f, (float)material["emissiveFactor"]![1]!);
        Assert.Equal(4f, (float)material["extensions"]![GltfSurfaceSlots.EmissiveStrength]!["emissiveStrength"]!);
        Assert.Contains(GltfSurfaceSlots.EmissiveStrength, slots.Extensions);
    }

    [Fact]
    public void AGlowShapedByAMaskIsLeftOut()
    {
        SurfaceGlow glow = new(new SurfaceMap("checker"), Vector3.One) { Mask = new SurfaceMap("checker", 1) };
        Assert.Null(Write(new Surface(null, null, null, null, null, glow), out _)["emissiveTexture"]);
    }

    [Fact]
    public void ATextureMatrixBecomesOffsetRotationAndScale()
    {
        Assert.Null(GltfSurfaceSlots.Moved(Matrix3x2.Identity));
        Assert.Null(GltfSurfaceSlots.Moved(TextureMatrix.Of(0, new Vector2(2f, 3f), 0.5f, Vector2.Zero)));
        Matrix3x2 m = TextureMatrix.Of(0, new Vector2(2f, 2f), 0.5f, new Vector2(0.1f, 0.2f));
        JsonObject moved = GltfSurfaceSlots.Moved(m)!;
        float turn = (float)moved["rotation"]!, sx = (float)moved["scale"]![0]!, sy = (float)moved["scale"]![1]!;
        // The specification's matrix, for a point as a column.
        Vector2 point = new(0.3f, 0.7f), expected = Vector2.Transform(point, m);
        Vector2 got = new(sx * MathF.Cos(turn) * point.X + sy * MathF.Sin(turn) * point.Y + (float)moved["offset"]![0]!, -sx * MathF.Sin(turn) * point.X + sy * MathF.Cos(turn) * point.Y + (float)moved["offset"]![1]!);
        Assert.Equal(expected.X, got.X, 3);
        Assert.Equal(expected.Y, got.Y, 3);
    }

    [Fact]
    public void ASkewedMatrixIsLeftOut() => Assert.Null(GltfSurfaceSlots.Moved(new Matrix3x2(1f, 0.5f, 0.2f, 1f, 0f, 0f)));
}
