namespace BfresStudio;

/// <summary>What is in a picture that decides how it can be stored, measured by whoever loads it.</summary>
/// <param name="HasAlpha">Some pixel is not opaque, so a format without alpha would lose something.</param>
/// <param name="IsGrey">Every pixel has equal red, green and blue, so one channel holds it all.</param>
/// <param name="LooksLikeNormalMap">The picture is the blue-violet or yellow of a tangent-space normal map: its pixels sit near (0.5, 0.5, 1) or carry no blue at all.</param>
/// <param name="Detail">How much fine detail the picture has: the mean difference in brightness between neighbouring pixels of a small copy of it, times eight. A smooth picture needs few bits, a busy one many, which is what the Switch 2 game's tool weighs when it picks a block size.</param>
/// <param name="Contrast">The spread of the picture's brightness (its standard deviation, 0 to 128) in the same small copy.</param>
/// <param name="Colour">How far from grey the colours are: the mean difference between a pixel's strongest and weakest channel, 0 to 255.</param>
/// <param name="Coarse">The same measure of detail on a copy half the size again: detail that survives the smaller copy is broad, and detail that does not is fine grain.</param>
/// <param name="Flat">How much of the picture is smooth, in thousandths of its neighbouring pixel pairs that differ by two levels of brightness or less.</param>
/// <param name="Clear">How much of the picture is not opaque, in thousandths of its pixels: a cut-out leaf has a lot, an edge that is only antialiased a little.</param>
public readonly record struct PictureTraits(bool HasAlpha, bool IsGrey, bool LooksLikeNormalMap, int Detail = 0, int Contrast = 0, int Colour = 0, int Clear = 0, int Coarse = 0, int Flat = 0)
{
    // A flat picture still counts as measured; all zeros means nobody measured.
    public bool IsMeasured => Flat > 0 || Detail > 0 || Contrast > 0;
}

/// <summary>How much the stored texture may cost, as a number of steps from the game's own habits for that kind of texture: 0 follows them, each step up spends more space for fewer artefacts (a smaller ASTC block, BC7 for what the
/// game kept in BC1 or BC3) and each step down saves space (a larger ASTC block, BC1 or BC3 for BC7).</summary>
/// <remarks>The game's tool picks an ASTC block size from the original picture and a quality target the studio cannot see, so the size it chose cannot be told from the picture alone; this lets the person choose instead.</remarks>
public static class TextureQuality
{
    public const int Lowest = -4;
    public const int Game = 0;
    public const int Highest = 4;

    public static int Clamp(int steps) => Math.Clamp(steps, Lowest, Highest);

    public static string Describe(int steps) => steps switch
    {
        0 => "Game",
        > 0 => $"Game +{steps}",
        _ => $"Game {steps}",
    };
}

/// <summary>How a picture is to be stored as a game texture: the format, the channel selectors the shader reads it through, the size and the number of mip levels.</summary>
/// <param name="Swizzle">What each of the texture's four channels reads from, as letters: <c>R</c>, <c>G</c>, <c>B</c>, <c>A</c>, <c>0</c>, <c>1</c> (<c>RRR1</c> is a grey map, <c>RG11</c> a two-channel normal map).</param>
/// <param name="Packing">What the encoder puts in the stored channels, so the picture ends up where the swizzle reads it.</param>
/// <param name="LinearLight">The colour is gamma-encoded, so smaller levels average it in linear light. That is so for an sRGB format and for an albedo map, which the game's renderer reads as sRGB whatever its format says.</param>
/// <param name="IsNormalMap">The colour channels are the X, Y and Z of a normal, so smaller levels average them as vectors and make them unit length again.</param>
public sealed record TexturePlan(StoredFormat Target, string Swizzle, int Width, int Height, int Mips, TexturePacking Packing, string Why, bool LinearLight = false, bool IsNormalMap = false)
{
    // Set for a mapping picked by hand: the layout the picture was made for, whose look the new one keeps.
    public StoredLayout? From { get; init; }
}

/// <summary>How the pixels of a picture fill the channels of a stored texture.</summary>
public enum TexturePacking
{
    Colour,

    Luminance,

    NormalXY,

    // X in red, Y in alpha, as ASTC normal maps are kept.
    NormalXA,

    // Brightness in red and alpha in green, read as RRRG.
    LuminanceAlpha,

    // Channels read out of their usual places.
    Custom,
}

/// <summary>Decides how a new texture is stored so that it matches what the game would have done: by its name (which says what it is for), its size and its picture.</summary>
/// <remarks>
/// <para>Names say what a texture is for (<c>_Alb</c> colour, <c>_Nrm</c> normal map, <c>_Rgh</c> roughness). The rules in <c>TextureRules.Generated.cs</c> were learnt from every texture of the three
/// games (<c>tools/TextureRules</c>).</para>
/// <para>They match the game's format for 95% of TotK's, 95% of BotW's and 80% of OoT's (given <see cref="PictureTraits"/>), and the channel selectors for 81%, 99% and 99% once the format is right.
/// The picture then corrects any guess that would lose alpha, a normal map's layout or a mask's brightness.</para>
/// </remarks>
public static partial class TextureRules
{
    public const int MaxSide = 2048;

    // For kinds the game has too few textures of to learn from.
    public const string UnlearntFamily = "?";

    // Smallest file first.
    internal static readonly string[] AstcLadder = ["12x12", "10x10", "10x8", "8x8", "8x6", "8x5", "6x6", "6x5", "5x5", "5x4", "4x4"];

    public static StoredFormat Choose(TextureGame game, string name, int width, int height, PictureTraits picture = default) =>
        picture.IsMeasured ? Learned(game, TextureName.Role(name), TextureName.Prefix(name), width, height, picture) : LearnedByName(game, TextureName.Role(name), TextureName.Prefix(name), width, height);

    public static string Swizzle(TextureGame game, string name, string family) => LearnedSwizzle(game, TextureName.Role(name), family);

    public static int MipCount(StoredFormat target, int width, int height) =>
        target.Family is "R16" or "RGBA16F" or "R11G11B10" ? 1 : FullChain(width, height);

    // The full chain, except textures never sampled at a distance, such as lightmaps.
    public static int MipCount(TextureGame game, string name, StoredFormat target, int width, int height)
    {
        string role = TextureName.Role(name), prefix = TextureName.Prefix(name);
        bool whole = game switch
        {
            TextureGame.Oot => prefix == "RBake" || role is "Vpp" or "Vsp" or "Vrp" or "Vfc" or "Vfi" or "Vfp",
            TextureGame.Botw => prefix == "MergedGrudge",
            _ => false,
        };
        return whole ? 1 : MipCount(target, width, height);
    }

    private static int FullChain(int width, int height) => 1 + (int)Math.Floor(Math.Log2(Math.Max(1, Math.Max(width, height))));

    // 8-bit pictures can't fill the 16-bit, float or signed formats.
    public static bool IsMakeable(string family) => family is "BC1" or "BC3" or "BC4" or "BC5" or "BC7" or "R8" or "RG8" or "RGBA8" || family.StartsWith("ASTC_", StringComparison.Ordinal);

    // The nearest writable format.
    private static StoredFormat Makeable(StoredFormat target) => target.Family switch
    {
        "BC5S" => target with { Family = "BC5" },
        "BC4S" => target with { Family = "BC4" },
        "BC6H" => new StoredFormat("BC7", false),
        "R16" => new StoredFormat("R8", false),
        "RGBA16F" or "R11G11B10" => new StoredFormat("RGBA8", false),
        _ => IsMakeable(target.Family) ? target : new StoredFormat("BC7", target.Srgb),
    };

    public static TexturePlan Plan(TextureGame game, string name, int width, int height, PictureTraits picture, int quality = TextureQuality.Game)
    {
        double scale = Math.Min(1.0, (double)MaxSide / Math.Max(width, height));
        int w = Math.Max(1, (int)Math.Round(width * scale)), h = Math.Max(1, (int)Math.Round(height * scale));
        string role = TextureName.Role(name);
        StoredFormat target = role == TextureName.Unknown ? Guess(game, picture) : Choose(game, name, w, h, picture);
        // Rare kinds go by the picture too.
        bool byPicture = role == TextureName.Unknown || target.Family == UnlearntFamily;
        if (byPicture && role != TextureName.Unknown) target = Guess(game, picture);
        string why = role == TextureName.Unknown ? "the name says nothing, so by the picture" : byPicture ? $"the game has no {role} textures to follow, so by the picture" : $"the game's own choice for {role} textures";
        string swizzle = Swizzle(game, name, target.Family);
        if (byPicture) swizzle = DefaultSwizzle(target.Family, picture);
        // Mip count follows the game's format, even one the studio can't write.
        int mips = MipCount(game, name, target, w, h);
        if (!IsMakeable(target.Family))
        {
            StoredFormat instead = Makeable(target);
            why += $"; {target.Family} cannot be written from a picture, so {instead.Family}";
            target = instead;
        }

        if (picture.HasAlpha && target.Family == "BC1")
        {
            // The Switch 1 game's sRGB alpha colour is BC3; the Switch 2 game's is BC7.
            target = new StoredFormat(game == TextureGame.Oot ? "BC7" : "BC3", true);
            swizzle = "RGBA";
            why += "; BC1 has no alpha, so " + target.Family;
        }

        quality = TextureQuality.Clamp(quality);
        if (quality != 0)
        {
            StoredFormat moved = Shift(target, quality, swizzle, picture.HasAlpha);
            if (moved != target)
            {
                why += $"; {(quality > 0 ? "raised" : "lowered")} from {target.Family} to {moved.Family}";
                target = moved;
            }
        }

        TexturePacking packing = PackingOf(target.Family, swizzle);
        if (packing == TexturePacking.Colour && picture.HasAlpha && swizzle == "RGB1") swizzle = "RGBA";
        (bool linear, bool normal) = Averaging(packing, target, role, picture);
        return new TexturePlan(target, swizzle, w, h, Math.Min(mips, FullChain(w, h)), packing, why, linear, normal);
    }

    internal static (bool LinearLight, bool IsNormalMap) Averaging(TexturePacking packing, StoredFormat target, string role, PictureTraits picture)
    {
        bool normal = packing == TexturePacking.Colour && (picture.LooksLikeNormalMap || role == "Nrm");
        return (packing == TexturePacking.Colour && !normal && (target.Srgb || role == "Alb"), normal);
    }

    internal static TexturePacking PackingOf(string family, string swizzle)
    {
        if (family is "BC4" or "R8" or "R16" || swizzle is "RRRR" or "RRR1" or "R000") return TexturePacking.Luminance;
        if (swizzle == "RRRG") return TexturePacking.LuminanceAlpha;
        if (swizzle == "RA01") return TexturePacking.NormalXA;
        // Each channel in its own place, or fixed.
        bool straight = swizzle.Select((letter, i) => letter is '0' or '1' || letter == "RGBA"[i]).All(own => own);
        if (swizzle is "RG11" or "RG01" or "RGGG" || (straight && family is "BC5" or "BC5S" or "RG8")) return TexturePacking.NormalXY;
        return straight ? TexturePacking.Colour : TexturePacking.Custom;
    }

    private static StoredFormat Guess(TextureGame game, PictureTraits picture)
    {
        if (picture.IsGrey && !picture.HasAlpha) return new StoredFormat("BC4", false);
        if (picture.LooksLikeNormalMap) return game == TextureGame.Oot ? new StoredFormat("ASTC_5x5", false) : new StoredFormat("BC5", false);
        if (picture.HasAlpha) return game == TextureGame.Oot ? new StoredFormat("BC7", true) : new StoredFormat("BC3", true);
        return game is TextureGame.Oot or TextureGame.Botw ? new StoredFormat("BC1", true) : new StoredFormat("BC1", false);
    }

    private static string DefaultSwizzle(string family, PictureTraits picture) => family switch
    {
        "BC4" or "R8" => "RRR1",
        "BC5" or "BC5S" or "RG8" => "RG11",
        "ASTC_5x5" when picture.LooksLikeNormalMap => "RA01",
        _ => picture.HasAlpha ? "RGBA" : "RGB1",
    };

    // Steps move along the ASTC block sizes; BC1 and BC3 go to BC7 on the first step up, and BC7 comes down on the second step down. One and two channel formats stay.
    private static StoredFormat Shift(StoredFormat target, int steps, string swizzle, bool hasAlpha)
    {
        if (target.Family.StartsWith("ASTC_", StringComparison.Ordinal))
        {
            int at = Array.IndexOf(AstcLadder, target.Family[5..]);
            if (at < 0) return target;
            return target with { Family = "ASTC_" + AstcLadder[Math.Clamp(at + steps, 0, AstcLadder.Length - 1)] };
        }

        if (steps > 0 && target.Family is "BC1" or "BC3") return new StoredFormat("BC7", target.Srgb);
        if (steps <= -2 && target.Family == "BC7")
        {
            if (swizzle == "RGB1") return target with { Family = "BC1" };
            if (swizzle == "RGBA" && hasAlpha) return target with { Family = "BC3" };
        }

        return target;
    }
}
