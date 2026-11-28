namespace BfresStudio;

/// <summary>How the bytes of a <see cref="TextureImage"/> level are laid out; the block-compressed encodings are the ones desktop GPUs read as they are.</summary>
public enum PixelEncoding
{
    Rgba8,
    Rgba8Srgb,
    Bc1,
    Bc1Srgb,
    Bc2,
    Bc2Srgb,
    Bc3,
    Bc3Srgb,
    Bc4,
    Bc4Snorm,
    Bc5,
    Bc5Snorm,
    Bc7,
    Bc7Srgb,
}

/// <summary>A texture ready to upload: its size, encoding, every mip level from the largest down, and the four channel sources it was stored with.</summary>
/// <remarks>Channels are packed one byte each, red's source in the low byte, numbered as BNTX numbers them: zero 0, one 1, red 2, green 3, blue 4, alpha 5.</remarks>
public sealed record TextureImage(string Name, int Width, int Height, PixelEncoding Encoding, IReadOnlyList<byte[]> Levels, uint Channels)
{
    // Set for a texture stored in one or two channels. Those have no sRGB form, so a colour read from one is in linear values.
    public bool Linear { get; init; }

    // Set where blue was worked out from red and green, as for a normal map: the 0 or 1 the file itself gives blue, which is what a colour read from the texture has.
    public float? RebuiltBlue { get; init; }
}
