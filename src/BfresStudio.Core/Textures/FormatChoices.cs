namespace BfresStudio;

/// <summary>The formats a texture can be told to use instead of the rules' choice, and how its picture is laid out in the one that is picked.</summary>
/// <remarks>
/// <para>
/// A texture keeps the channel selectors of the plan it started from wherever the picked format has room for them, so the shader goes on reading what it read before. A format with fewer channels keeps as many as fit. A picture the plan
/// cut down to one or two channels, though it is neither grey nor a normal map, gets its colour back in a format with room for it.
/// </para>
/// <para>
/// A game's texture files do not hold every format in both colour spaces: a TXTG (Tears of the Kingdom) has sRGB only for BC1, BC3 and ASTC, and BC3 only in sRGB; a BNTX has sRGB for BC1, BC3, BC7, RGBA8 and ASTC.
/// </para>
/// </remarks>
public static class FormatChoices
{
    // The families with one block size, in the order they are offered.
    public static IReadOnlyList<string> Plain { get; } = ["BC1", "BC3", "BC4", "BC5", "BC7", "R8", "RG8", "RGBA8"];

    // The ASTC families, from the smallest block (the sharpest) to the largest (the smallest file).
    public static IReadOnlyList<string> Astc { get; } = [.. TextureRules.AstcLadder.Reverse().Select(size => "ASTC_" + size)];

    public static int Channels(string family) => family switch
    {
        "BC4" or "R8" => 1,
        "BC5" or "RG8" => 2,
        "BC1" => 3,
        _ => 4,
    };

    public static double BitsPerPixel(string family)
    {
        if (family.StartsWith("ASTC_", StringComparison.Ordinal) && family[5..].Split('x') is [var w, var h]) return 128.0 / (int.Parse(w) * int.Parse(h));
        return family switch
        {
            "BC1" or "BC4" => 4,
            "RG8" => 16,
            "RGBA8" => 32,
            _ => 8,
        };
    }

    // Whether the game's texture files can hold this format; with no game known, whether a BNTX can.
    public static bool CanStore(TextureGame? game, StoredFormat format)
    {
        bool astc = format.Family.StartsWith("ASTC_", StringComparison.Ordinal);
        if (game == TextureGame.Totk) return astc || format.Family == "BC1" || (format.Family == "BC3") == format.Srgb;
        return !format.Srgb || astc || format.Family is "BC1" or "BC3" or "BC7" or "RGBA8";
    }

    // The format picking a family gives: in the colour space the texture is in now where that was a choice between two, else the one it started in, and else the only one the family has.
    public static StoredFormat Pick(TextureGame? game, string family, StoredFormat current, StoredFormat start)
    {
        bool chosen = CanStore(game, current with { Srgb = !current.Srgb }) && CanStore(game, current);
        StoredFormat wanted = new(family, chosen ? current.Srgb : start.Srgb);
        return CanStore(game, wanted) ? wanted : wanted with { Srgb = !wanted.Srgb };
    }

    // The plan for storing a texture in a format picked by hand; picking the format the starting plan already has gives that plan back unchanged.
    public static TexturePlan Apply(TexturePlan start, string name, StoredFormat format, PictureTraits picture)
    {
        if (format == start.Target) return start;
        string swizzle = Layout(start, format.Family, picture);
        TexturePacking packing = TextureRules.PackingOf(format.Family, swizzle);
        (bool linear, bool normal) = TextureRules.Averaging(packing, format, TextureName.Role(name), picture);
        return start with { Target = format, Swizzle = swizzle, Packing = packing, LinearLight = linear, IsNormalMap = normal, Why = "chosen by hand" };
    }

    // The plan for a picture that takes a texture's place: that texture's format and selectors where a picture can be stored so, else the rules' own choice.
    public static TexturePlan Keep(TexturePlan rules, StoredLayout? kept, TextureGame game, string name, PictureTraits picture)
    {
        if (kept is null || !TextureRules.IsMakeable(kept.Format.Family) || !CanStore(game, kept.Format) || !Packs(kept)) return rules;
        TexturePacking packing = TextureRules.PackingOf(kept.Format.Family, kept.Swizzle);
        (bool linear, bool normal) = TextureRules.Averaging(packing, kept.Format, TextureName.Role(name), picture);
        int mips = TextureRules.MipCount(game, name, kept.Format, rules.Width, rules.Height);
        return rules with { Target = kept.Format, Swizzle = kept.Swizzle, Mips = mips, Packing = packing, LinearLight = linear, IsNormalMap = normal, Why = "as the texture it replaces" };
    }

    // Whether the encoder puts a picture's channels where these selectors read them from; a format of one channel holds the brightness, wherever it is read.
    private static bool Packs(StoredLayout layout) => Channels(layout.Format.Family) == 1 ? layout.Swizzle.Contains('R')
        : layout.Swizzle is "RRR1" or "RRRR" or "R000" or "RRRG" or "RG11" or "RG01" or "RGGG" or "RA01" || layout.Swizzle.StartsWith("RGB", StringComparison.Ordinal);

    // The selectors for the picked family: the starting plan's own where the channels it stores fit, else as near as the family's channels allow.
    private static string Layout(TexturePlan start, string family, PictureTraits picture)
    {
        int room = Channels(family);
        if (start.Packing != TexturePacking.Colour && room >= 3 && !picture.IsGrey && !picture.LooksLikeNormalMap) return picture.HasAlpha && room == 4 ? "RGBA" : "RGB1";
        int needed = start.Packing switch
        {
            TexturePacking.Luminance => 1,
            TexturePacking.NormalXY or TexturePacking.LuminanceAlpha => 2,
            TexturePacking.NormalXA => 4,
            _ => start.Swizzle.Contains('A') ? 4 : 3,
        };
        if (needed <= room) return start.Swizzle;
        if (room == 1) return "RRR1";
        // X and Y move to red and green, read as they were: the third channel stays zero for a map that had it so.
        if (start.Packing == TexturePacking.NormalXA) return "RG01";
        return room == 2 ? "RG11" : start.Swizzle.Replace('A', '1');
    }
}
