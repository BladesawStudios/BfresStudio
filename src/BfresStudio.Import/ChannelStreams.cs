using System.Buffers.Binary;
using BfresSharp.Gx2;
using BfresSharp.Model.Geometry;

namespace BfresStudio.Import;

/// <summary>Reads the colour sets and further sets of texture coordinates of a vertex buffer, and lays them out for a new object.</summary>
/// <remarks>A new object stores values exactly: colours that are all whole bytes of 0..1 as bytes, and anything else as floats.</remarks>
internal static class ChannelStreams
{
    // Every colour set and further set of texture coordinates the buffer holds.
    public static List<VertexChannel> Read(VertexBuffer buffer, int count)
    {
        List<VertexChannel> channels = [];
        Span<uint> words = stackalloc uint[4];
        foreach (string name in VertexChannel.Ordered(buffer.Attributes.Keys))
        {
            if (BfresImporter.Find(buffer, name) is not { } attribute) continue;
            VertexChannel channel = new(name, new float[count * (VertexChannel.IsColour(name) ? 4 : 2)]);
            for (int v = 0; v < count; v++)
            {
                attribute.Read(v, words);
                BfresImporter.Store(channel.Values, v, channel.Width, words);
            }

            channels.Add(channel);
        }

        return channels;
    }

    public static (GX2AttribFormat Format, int Stride, byte[] Data) Of(VertexChannel channel)
    {
        float[] values = channel.Values;
        if (channel.Colour && values.All(WholeByte))
            return (GX2AttribFormat.Format_8_8_8_8_UNorm, 4, [.. values.Select(v => (byte)MathF.Round(v * 255f))]);
        return (channel.Colour ? GX2AttribFormat.Format_32_32_32_32_Single : GX2AttribFormat.Format_32_32_Single, channel.Width * 4, Floats(values));
    }

    public static byte[] Floats(float[] values)
    {
        byte[] bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    private static bool WholeByte(float value) => value is >= 0f and <= 1f && MathF.Abs(value * 255f - MathF.Round(value * 255f)) < 1e-4f;
}
