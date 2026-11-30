using BfresSharp.Gx2;

namespace BfresStudio.Import.Tests;

public sealed class ChannelStreamsTests
{
    [Fact]
    public void ColoursOfWholeBytesAreStoredAsBytes()
    {
        (GX2AttribFormat format, int stride, byte[] data) = ChannelStreams.Of(new VertexChannel("_c0", [0, 1, 51 / 255f, 1]));
        Assert.Equal((GX2AttribFormat.Format_8_8_8_8_UNorm, 4), (format, stride));
        Assert.Equal([0, 255, 51, 255], data);
    }

    [Fact]
    public void AnyOtherValueIsStoredAsAFloat()
    {
        Assert.Equal(GX2AttribFormat.Format_32_32_32_32_Single, ChannelStreams.Of(new VertexChannel("_c0", [2, 0, 0, 1])).Format);
        Assert.Equal(GX2AttribFormat.Format_32_32_32_32_Single, ChannelStreams.Of(new VertexChannel("_c0", [0.3f, 0, 0, 1])).Format);
        (GX2AttribFormat format, int stride, byte[] data) = ChannelStreams.Of(new VertexChannel("bake", [0, 1]));
        Assert.Equal((GX2AttribFormat.Format_32_32_Single, 8, 8), (format, stride, data.Length));
    }
}
