using System.Text;

namespace BfresStudio.Import.Tests;

public sealed class DamagedFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "damaged-" + Guid.NewGuid().ToString("N"));

    public DamagedFileTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    private static byte[] Gltf(string rest) => Encoding.UTF8.GetBytes("{\"asset\":{\"version\":\"2.0\"}," + rest + "}");

    private static string Mesh(string accessor) =>
        "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}],\"nodes\":[{\"mesh\":0}],\"accessors\":[" + accessor + "]";

    [Theory]
    // Nodes that hang from each other.
    [InlineData("\"nodes\":[{\"children\":[1]},{\"children\":[0]}],\"skins\":[{\"joints\":[0,1]}]")]
    [InlineData("\"nodes\":{}, \"skins\":[{\"joints\":[\"one\"]}]")]
    public void AGltfWithBrokenNodesIsDamaged(string rest) =>
        Assert.Throws<DamagedFileException>(() => GltfModelReader.Read(Gltf(rest), "broken.gltf"));

    [Theory]
    [InlineData("{\"count\":3,\"componentType\":5126}")]
    [InlineData("{\"type\":\"VEC3\",\"count\":3,\"componentType\":5126,\"sparse\":{\"count\":1}}")]
    [InlineData("{\"type\":\"VEC9\",\"count\":3,\"componentType\":5126}")]
    public void AGltfWithABrokenAccessorIsDamaged(string accessor) =>
        Assert.Throws<DamagedFileException>(() => GltfModelReader.Read(Gltf(Mesh(accessor)), "broken.gltf"));

    [Fact]
    public void ADamagedGltfIsToldOfAsItIsPickedAndAsItIsDropped()
    {
        string path = Path.Combine(_folder, "broken.glb");
        File.WriteAllBytes(path, [1, 2, 3, 4]);
        DamagedFileException picked = Assert.Throws<DamagedFileException>(() => ModelSources.Open(path));
        Assert.StartsWith("broken.glb could not be read.", picked.Message);
        Assert.Throws<DamagedFileException>(() => GltfImporter.HasAnimations(File.ReadAllBytes(path), path));
    }

    [Theory]
    [InlineData("a.bfres")]
    [InlineData("a.sbfres")]
    [InlineData("a.bfres.mc")]
    public void ADamagedModelFileIsDamaged(string name)
    {
        string path = Path.Combine(_folder, name);
        byte[] whole = BfresImporterTests.TexturedQuad();
        File.WriteAllBytes(path, name.EndsWith(".sbfres", StringComparison.Ordinal) ? Yaz0Sharp.Yaz0.Compress(whole)[..40] : whole[..(whole.Length / 3)]);
        Assert.Throws<DamagedFileException>(() => BfresImporter.Load(path, []));
    }

    [Fact]
    public void AMeshCodecFileOfANewerVersionIsNotCalledDamaged()
    {
        string path = Path.Combine(_folder, "newer.bfres.mc");
        File.WriteAllBytes(path, [.. "MCPK"u8, 0, 0, 1, 0, 0, 16, 0, 0, 0, 0, 0, 0]);
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => BfresImporter.Load(path, []));
        Assert.Contains("mesh codec", error.Message);
    }

    [Fact]
    public void ADamagedTextureFileIsDamaged()
    {
        string path = Path.Combine(_folder, "a.txtg");
        File.WriteAllBytes(path, [1, 2, 3, 4, 5, 6, 7, 8]);
        Assert.Throws<DamagedFileException>(() => TextureBaker.ReadGameFile(path, []));
    }
}
