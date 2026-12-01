namespace BfresStudio;

/// <summary>Moves a picture's channels into the ones a texture stores and back, as the texture's channel mapping says.</summary>
/// <remarks>
/// A mapping is four letters, what the shader reads as red, green, blue and alpha: a stored channel, 0 or 1. A texture with one stored channel in use is given and shown as a grey picture, and a normal map's
/// X and Y are the picture's red and green.
/// </remarks>
public static class ChannelMapping
{
    private const string Letters = "RGBA";

    // The picture's channels as the plan stores them.
    public static byte[] Pack(byte[] rgba, TexturePlan plan)
    {
        bool single = IsSingle(plan.Target.Family, plan.Swizzle);
        // A mapping picked by hand is filled with what the shader read before. One grey channel for another is only read differently.
        if (plan.From is { } from && !(single && IsSingle(from.Format.Family, from.Swizzle))) return Fill(Look(rgba, from), plan.Swizzle);
        return single ? Grey(rgba, plan.Target.Family, plan.Swizzle) : Fill(rgba, plan.Swizzle);
    }

    // The picture a stored texture is given as, which Pack puts back.
    public static byte[] Unpack(byte[] channels, TexturePacking packing, string family, string swizzle)
    {
        if (packing == TexturePacking.Colour) return channels;
        if (packing == TexturePacking.Custom) return Read(channels, swizzle);
        int grey = SingleChannel(family, swizzle);
        byte[] picture = new byte[channels.Length];
        for (int i = 0; i < channels.Length; i += 4)
        {
            byte r = channels[i], one = channels[i + grey];
            (picture[i], picture[i + 1], picture[i + 2], picture[i + 3]) = packing switch
            {
                TexturePacking.Luminance => (one, one, one, (byte)255),
                TexturePacking.LuminanceAlpha => (r, r, r, channels[i + 1]),
                TexturePacking.NormalXY => (r, channels[i + 1], (byte)0, (byte)255),
                _ => (r, channels[i + 3], (byte)0, (byte)255),
            };
        }

        return picture;
    }

    private static bool IsSingle(string family, string swizzle) => FormatChoices.Channels(family) == 1 || swizzle.Where(Letters.Contains).Distinct().Count() == 1;

    private static int SingleChannel(string family, string swizzle) => FormatChoices.Channels(family) == 1 ? 0 : Math.Max(0, Letters.IndexOf(swizzle.FirstOrDefault(Letters.Contains)));

    private static byte[] Grey(byte[] rgba, string family, string swizzle)
    {
        bool alpha = SingleChannel(family, swizzle) == 3;
        byte[] stored = new byte[rgba.Length];
        for (int i = 0; i < rgba.Length; i += 4)
        {
            byte light = Brightness(rgba, i);
            (stored[i], stored[i + 1], stored[i + 2], stored[i + 3]) = (light, light, light, alpha ? light : (byte)255);
        }

        return stored;
    }

    // Each stored channel takes the first thing that reads it, and one read as red, green and blue alike takes the brightness.
    private static byte[] Fill(byte[] picture, string swizzle)
    {
        int[] from = [.. Letters.Select(letter => swizzle.IndexOf(letter))];
        bool[] grey = [.. Letters.Select(letter => swizzle.StartsWith(new string(letter, 3), StringComparison.Ordinal))];
        // Unread colour repeats red beside a read alpha or a grey red, which ASTC codes cheaply.
        bool repeat = from[3] >= 0 || grey[0];
        byte[] stored = new byte[picture.Length];
        for (int i = 0; i < picture.Length; i += 4)
            for (int c = 0; c < 4; c++)
                stored[i + c] = from[c] >= 0 ? grey[c] ? Brightness(picture, i) : picture[i + from[c]] : c == 3 ? (byte)255 : repeat ? stored[i] : (byte)0;
        return stored;
    }

    // What the shader reads once the picture is stored in a layout.
    private static byte[] Look(byte[] rgba, StoredLayout layout)
    {
        string family = layout.Format.Family;
        byte[] stored = IsSingle(family, layout.Swizzle) ? Grey(rgba, family, layout.Swizzle) : Fill(rgba, layout.Swizzle);
        // A channel the format lacks decodes as nothing, and alpha as opaque. BC1 can still cut out with its alpha.
        for (int c = FormatChoices.Channels(family); c < 4; c++)
        {
            if (c == 3 && family == "BC1") continue;
            for (int i = c; i < stored.Length; i += 4) stored[i] = c == 3 ? (byte)255 : (byte)0;
        }

        return Read(stored, layout.Swizzle);
    }

    private static byte[] Read(byte[] stored, string swizzle)
    {
        byte[] read = new byte[stored.Length];
        for (int i = 0; i < stored.Length; i += 4)
            for (int c = 0; c < 4; c++)
                read[i + c] = swizzle[c] switch { '0' => 0, '1' => 255, char letter => stored[i + Letters.IndexOf(letter)] };
        return read;
    }

    private static byte Brightness(byte[] rgba, int at) => (byte)Math.Clamp((int)Math.Round(0.299 * rgba[at] + 0.587 * rgba[at + 1] + 0.114 * rgba[at + 2]), 0, 255);
}
