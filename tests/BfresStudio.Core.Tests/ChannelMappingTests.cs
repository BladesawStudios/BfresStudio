namespace BfresStudio.Core.Tests;

public sealed class ChannelMappingTests
{
    private static readonly byte[] Pixel = [200, 100, 40, 160];

    private static TexturePlan Plan(string family, string swizzle) => new(new StoredFormat(family, false), swizzle, 1, 1, 1, TextureRules.PackingOf(family, swizzle), "");

    // What the shader reads from a stored pixel.
    private static byte[] Read(byte[] stored, string swizzle) => [.. swizzle.Select(letter => letter switch { '0' => (byte)0, '1' => (byte)255, _ => stored["RGBA".IndexOf(letter)] })];

    private static byte[] Mapped(string family, string from, string to) => Read(ChannelMapping.Pack(Pixel, Plan(family, to) with { From = new StoredLayout(new StoredFormat(family, false), from) }), to);

    [Theory]
    [InlineData("BC7", "RGBA", new byte[] { 200, 100, 40, 160 })]
    [InlineData("BC7", "RGB1", new byte[] { 200, 100, 40, 255 })]
    [InlineData("BC5", "RG11", new byte[] { 200, 100, 255, 255 })]
    [InlineData("BC7", "RA01", new byte[] { 200, 100, 0, 255 })]
    [InlineData("BC7", "RRRG", new byte[] { 123, 123, 123, 160 })]
    [InlineData("BC4", "RRR1", new byte[] { 123, 123, 123, 255 })]
    [InlineData("BC7", "BGRA", new byte[] { 200, 100, 40, 160 })]
    public void APictureIsReadBackAsFarAsTheMappingHoldsIt(string family, string swizzle, byte[] read) => Assert.Equal(read, Read(ChannelMapping.Pack(Pixel, Plan(family, swizzle)), swizzle));

    [Theory]
    [InlineData("RGBA", "BGRA", new byte[] { 200, 100, 40, 160 })]
    [InlineData("RGBA", "RGB1", new byte[] { 200, 100, 40, 255 })]
    [InlineData("RGB1", "RGBA", new byte[] { 200, 100, 40, 255 })]
    [InlineData("RGBA", "RRR1", new byte[] { 123, 123, 123, 255 })]
    [InlineData("RA01", "RG01", new byte[] { 200, 100, 0, 255 })]
    [InlineData("RG11", "RA01", new byte[] { 200, 100, 0, 255 })]
    public void AChangeOfMappingKeepsWhatTheShaderReads(string from, string to, byte[] read) => Assert.Equal(read, Mapped("BC7", from, to));

    [Fact]
    public void OneGreyChannelForAnotherIsOnlyReadDifferently()
    {
        byte[] grey = [90, 90, 90, 255];
        TexturePlan plan = Plan("BC4", "111R") with { From = new StoredLayout(new StoredFormat("BC4", false), "RRR1") };
        Assert.Equal(new byte[] { 255, 255, 255, 90 }, Read(ChannelMapping.Pack(grey, plan), "111R"));
    }

    [Theory]
    [InlineData("BC7", "BGRA")]
    [InlineData("BC7", "GGG1")]
    [InlineData("BC5", "GR11")]
    [InlineData("BC7", "RA01")]
    [InlineData("BC7", "RRRG")]
    public void AStoredTextureSurvivesBeingUnpackedAndPackedAgain(string family, string swizzle)
    {
        byte[] stored = ChannelMapping.Pack(Pixel, Plan(family, swizzle));
        byte[] picture = ChannelMapping.Unpack(stored, TextureRules.PackingOf(family, swizzle), family, swizzle);
        Assert.Equal(Read(stored, swizzle), Read(ChannelMapping.Pack(picture, Plan(family, swizzle)), swizzle));
    }
}
