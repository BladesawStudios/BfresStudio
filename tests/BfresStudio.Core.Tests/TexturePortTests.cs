namespace BfresStudio.Core.Tests;

public sealed class TexturePortTests
{
    private static MaterialTexture[] Old(params (string Sampler, string Texture)[] bindings) => [.. bindings.Select(b => new MaterialTexture(b.Sampler, b.Texture))];

    [Fact]
    public void ASamplerTakesTheTextureOfTheSameNameOrElseOfTheSameStemAndLayer()
    {
        TexturePort port = TexturePort.Plan(Old(("_a0", "skin"), ("_n0", "bumps"), ("_rgh0", "rough")), ["_a0", "n0", "_rgh0", "rgh0"]);
        Assert.Equal(["skin", "bumps", "rough", "rough"], port.Textures);
        Assert.Empty(port.Dropped);
    }

    [Fact]
    public void ATextureIsNeverMovedToAnotherStemOrLayer()
    {
        TexturePort port = TexturePort.Plan(Old(("_a0", "skin"), ("_rgh0", "rough"), ("_a1", "dirt")), ["_a0", "_rah0", "_a2"]);
        Assert.Equal(["skin", null, null], port.Textures);
        Assert.Equal(["_rgh0", "_a1"], port.Dropped.Select(t => t.Sampler));
    }

    [Fact]
    public void AnEmptySlotLeavesTheTextureTheNewMaterialCameWith()
    {
        TexturePort port = TexturePort.Plan(Old(("_a0", ""), ("_n0", "bumps")), ["_a0", "_n0"]);
        Assert.Equal([null, "bumps"], port.Textures);
        Assert.Empty(port.Dropped);
    }
}
