namespace BfresStudio;

/// <summary>The formats a texture can be told to use instead of the rules' choice, and how its picture is laid out in the one that is picked.</summary>
/// <remarks>
/// <para>A texture keeps its plan's channel selectors where the new format has room; fewer channels keep what fits, and a picture cut to one or two channels gets its colour back when there is
/// room. A mapping picked by hand stays through format changes that have its channels.</para>
/// <para>TXTGs have sRGB only for BC1, BC3 and ASTC, with BC3 only in sRGB; BNTXs have sRGB for BC1, BC3, BC7, RGBA8 and ASTC.</para>
/// </remarks>
public static class FormatChoices
{
    // Single block size families, in menu order.
    public static IReadOnlyList<string> Plain { get; } = ["BC1", "BC3", "BC4", "BC5", "BC7", "R8", "RG8", "RGBA8"];

    // Smallest block (sharpest) first.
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

    // With no game known, whether a BNTX can.
    public static bool CanStore(TextureGame? game, StoredFormat format)
    {
        bool astc = format.Family.StartsWith("ASTC_", StringComparison.Ordinal);
        if (game == TextureGame.Totk) return astc || format.Family == "BC1" || (format.Family == "BC3") == format.Srgb;
        return !format.Srgb || astc || format.Family is "BC1" or "BC3" or "BC7" or "RGBA8";
    }

    // Keeps the current colour space where there was a choice, else the starting one, else the only one.
    public static StoredFormat Pick(TextureGame? game, string family, StoredFormat current, StoredFormat start)
    {
        bool chosen = CanStore(game, current with { Srgb = !current.Srgb }) && CanStore(game, current);
        StoredFormat wanted = new(family, chosen ? current.Srgb : start.Srgb);
        return CanStore(game, wanted) ? wanted : wanted with { Srgb = !wanted.Srgb };
    }

    // Picking the starting format returns the starting plan.
    public static TexturePlan Apply(TexturePlan start, string name, StoredFormat format, PictureTraits picture)
    {
        return format == start.Target ? start : Chosen(start, name, format, Layout(start, format.Family, picture), picture);
    }

    // A mapping reads the channels the format stores. BC1 also has an alpha bit.
    public static bool Fits(string family, string swizzle) => swizzle.All(letter => "RGBA".IndexOf(letter) < Channels(family) || (letter == 'A' && family == "BC1"));

    // A mapping picked by hand stays where the new format has its channels.
    public static TexturePlan Reformat(TexturePlan start, TexturePlan current, string name, StoredFormat format, PictureTraits picture) =>
        current.From is not null && Fits(format.Family, current.Swizzle) ? Map(start, name, format, current.Swizzle, picture) : Apply(start, name, format, picture);

    // Read through another mapping, the picture packed so the shader gets what the starting plan gave it, as far as the mapping can hold that.
    public static TexturePlan Map(TexturePlan start, string name, StoredFormat format, string swizzle, PictureTraits picture)
    {
        if (format == start.Target && swizzle == start.Swizzle) return start;
        StoredLayout? from = swizzle == start.Swizzle ? null : new StoredLayout(start.Target, start.Swizzle);
        return Chosen(start, name, format, swizzle, picture) with { From = from };
    }

    private static TexturePlan Chosen(TexturePlan start, string name, StoredFormat format, string swizzle, PictureTraits picture)
    {
        TexturePacking packing = TextureRules.PackingOf(format.Family, swizzle);
        (bool linear, bool normal) = TextureRules.Averaging(packing, format, TextureName.Role(name), picture);
        return start with { Target = format, Swizzle = swizzle, Packing = packing, LinearLight = linear, IsNormalMap = normal, Why = "chosen by hand" };
    }

    // Keeps the replaced texture's format and swizzle where a picture can be stored so, else follows the rules.
    public static TexturePlan Keep(TexturePlan rules, StoredLayout? kept, TextureGame game, string name, PictureTraits picture)
    {
        if (kept is null || !TextureRules.IsMakeable(kept.Format.Family) || !CanStore(game, kept.Format) || !Packs(kept)) return rules;
        TexturePacking packing = TextureRules.PackingOf(kept.Format.Family, kept.Swizzle);
        (bool linear, bool normal) = TextureRules.Averaging(packing, kept.Format, TextureName.Role(name), picture);
        int mips = TextureRules.MipCount(game, name, kept.Format, rules.Width, rules.Height);
        return rules with { Target = kept.Format, Swizzle = kept.Swizzle, Mips = mips, Packing = packing, LinearLight = linear, IsNormalMap = normal, Why = "as the texture it replaces" };
    }

    // A picture goes nowhere in a texture read as constants only. A one-channel format holds nothing but red.
    private static bool Packs(StoredLayout layout) => Channels(layout.Format.Family) == 1 ? layout.Swizzle.Contains('R') : layout.Swizzle.Any("RGBA".Contains);

    // The starting swizzle if its channels fit, else the closest the family allows.
    private static string Layout(TexturePlan start, string family, PictureTraits picture)
    {
        int room = Channels(family);
        if (start.Packing == TexturePacking.Custom) return Fits(family, start.Swizzle) ? start.Swizzle : room switch { 1 => "RRR1", 2 => "RG11", 3 => "RGB1", _ => "RGBA" };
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
        // X and Y move to red and green; the third channel stays zero if it was.
        if (start.Packing == TexturePacking.NormalXA) return "RG01";
        return room == 2 ? "RG11" : start.Swizzle.Replace('A', '1');
    }
}
