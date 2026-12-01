namespace BfresStudio;

/// <summary>The picture a texture of the open file is made from and how it is stored, kept so that its format can be chosen again without losing more each time.</summary>
/// <remarks>
/// <see cref="Base"/> is the plan a picked format is laid out from: the rules' own choice for a picture that was added (<see cref="HasAutomatic"/>), or the way the file stored a texture that was already in it, whose picture is then
/// its decoded channels put back where they came from. A texture with <see cref="WriteGameFile"/> set is also written as a game texture file when the model is saved.
/// </remarks>
public sealed record TextureSource(int Width, int Height, byte[] Rgba, TexturePlan Base, TexturePlan Plan, bool HasAutomatic, bool WriteGameFile)
{
    // The source of a texture that was already in the file, from its stored channels and what says how to read them.
    public static TextureSource FromStored(string name, StoredFormat stored, string swizzle, int width, int height, int mips, byte[] channels)
    {
        TexturePacking packing = TextureRules.PackingOf(stored.Family, swizzle);
        byte[] picture = Unpack(channels, packing);
        (bool linear, bool normal) = TextureRules.Averaging(packing, stored, TextureName.Role(name), PictureTraitsReader.Measure(picture, width, height));
        TexturePlan plan = new(stored, swizzle, width, height, mips, packing, "as the file stored it", linear, normal);
        return new TextureSource(width, height, picture, plan, plan, false, true);
    }

    // The reverse of the encoder's packing: grey from the one channel, with its alpha where it has one, or a normal's X and Y back in red and green.
    private static byte[] Unpack(byte[] channels, TexturePacking packing)
    {
        if (packing == TexturePacking.Colour) return channels;
        byte[] picture = new byte[channels.Length];
        for (int i = 0; i < channels.Length; i += 4)
        {
            byte r = channels[i];
            (picture[i], picture[i + 1], picture[i + 2], picture[i + 3]) = packing switch
            {
                TexturePacking.Luminance => (r, r, r, (byte)255),
                TexturePacking.LuminanceAlpha => (r, r, r, channels[i + 1]),
                TexturePacking.NormalXY => (r, channels[i + 1], (byte)0, (byte)255),
                _ => (r, channels[i + 3], (byte)0, (byte)255),
            };
        }

        return picture;
    }
}
