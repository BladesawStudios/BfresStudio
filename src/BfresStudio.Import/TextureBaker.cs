using BntxSharp;
using StbImageSharp;
using TexSharp;

namespace BfresStudio.Import;

/// <summary>A picture read from an image file: PNG, JPEG, TGA, BMP and the like, as RGBA8.</summary>
public sealed record LoadedPicture(int Width, int Height, byte[] Rgba);

/// <summary>Makes a BNTX texture from a picture as a <see cref="TexturePlan"/> says: packs the channels, scales to the planned size, builds the mip chain and encodes every level.</summary>
public static class TextureBaker
{
    /// <summary>Reads an image file; a file that is not an image throws <see cref="InvalidDataException"/>.</summary>
    public static LoadedPicture Read(string path)
    {
        try
        {
            ImageResult image = ImageResult.FromMemory(File.ReadAllBytes(path), ColorComponents.RedGreenBlueAlpha);
            return new LoadedPicture(image.Width, image.Height, image.Data);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or IndexOutOfRangeException)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} could not be read as an image: {e.Message}", e);
        }
    }

    /// <summary>The textures of a game texture file picked to be added: each texture of a BNTX (or <c>.bntx.zs</c>) by name with the whole file's bytes, so it can be copied as it is, or a TXTG decoded to a picture to be encoded again.</summary>
    public static (List<(string Name, byte[] Bntx)> Bntx, List<(string Name, LoadedPicture Picture)> Pictures) ReadGameFile(string path, IEnumerable<string> romfsPaths)
    {
        List<(string, byte[])> bntx = [];
        List<(string, LoadedPicture)> pictures = [];
        string name = Path.GetFileName(path);
        byte[] bytes = ModelFiles.ReadBytes(path, romfsPaths);
        if (BntxFile.IsBntx(bytes))
        {
            foreach (BntxTexture texture in BntxFile.Load(bytes).Textures) bntx.Add((texture.Name, bytes));
        }
        else if (name.Contains(".txtg", StringComparison.OrdinalIgnoreCase))
        {
            TxtgSharp.TxtgFile file = TxtgSharp.TxtgFile.FromBytes(bytes);
            pictures.Add((Path.GetFileNameWithoutExtension(name.Replace(".zs", "", StringComparison.OrdinalIgnoreCase)), new LoadedPicture(file.Width, file.Height, TxtgSharp.TxtgFileTexExtensions.Render(file, 0, 0))));
        }
        else throw new InvalidDataException($"{name} is not a BNTX or TXTG texture file.");

        return (bntx, pictures);
    }

    /// <summary>The TexSharp format a plan's family names, or null for one this can't make (BC6H holds HDR, which an 8-bit picture cannot fill).</summary>
    public static TextureFormat? FormatOf(string family) => family switch
    {
        "BC1" => TextureFormat.Bc1,
        "BC3" => TextureFormat.Bc3,
        "BC4" => TextureFormat.Bc4,
        "BC5" => TextureFormat.Bc5,
        "BC7" => TextureFormat.Bc7,
        "R8" => TextureFormat.R8,
        "RG8" => TextureFormat.RG8,
        "RGBA8" => TextureFormat.Rgba8,
        _ when family.StartsWith("ASTC_", StringComparison.Ordinal) && family[5..].Split('x') is [var w, var h] && int.TryParse(w, out int bw) && int.TryParse(h, out int bh) => TextureFormats.AstcFromFootprint(bw, bh),
        _ => null,
    };

    // The name the rules give a format, or null for one they have no family for.
    public static string? FamilyOf(TextureFormat format) => FormatChoices.Plain.Concat(FormatChoices.Astc).FirstOrDefault(f => FormatOf(f) == format);

    // The selectors a texture is read through, written as a plan writes them.
    public static string SwizzleOf(BntxTexture texture) => string.Concat(Enumerable.Range(0, 4).Select(i => i < texture.ChannelTypes.Length ? Letter(texture.ChannelTypes[i]) : "RGBA"[i]));

    public static BntxTexture Bake(string name, TexturePlan plan, byte[] rgba, int width, int height)
    {
        BntxTexture texture = new() { Name = name };
        BakeInto(texture, plan, rgba, width, height);
        return texture;
    }

    // Stores the picture in a texture as the plan says, keeping whatever else the texture carries.
    public static void BakeInto(BntxTexture texture, TexturePlan plan, byte[] rgba, int width, int height)
    {
        (TextureFormat format, DdsImage dds) = Encode(plan, rgba, width, height);
        texture.Format = (SurfaceFormat)BntxFormats.ToBntx(format, plan.Target.Srgb);
        texture.ChannelTypes = [.. plan.Swizzle.Select(Channel)];
        texture.ReplaceFromDds(dds);
    }

    // The format a texture can be changed from, or null when it cannot be: an array, a volume, a linear layout, or data an 8-bit picture does not hold (signed, floating-point or deeper).
    public static StoredFormat? StoredFormatOf(BntxTexture texture)
    {
        if (texture.ArrayLength != 1 || texture.Depth != 1 || texture.TileMode != TileMode.Default) return null;
        if (!BntxFormats.TryFromBntx((uint)texture.Format, out TextureFormat format, out bool srgb, out bool snorm) || snorm) return null;
        if (format is not (<= TextureFormat.Bgr5A1 and not TextureFormat.Rgb10A2 or >= TextureFormat.Bc1 and not TextureFormat.Bc6)) return null;
        return new StoredFormat(FamilyOf(format) ?? format.ToString().ToUpperInvariant(), srgb);
    }

    // What a texture that is already in a file is made from: its own channels, decoded.
    public static TextureSource SourceOf(BntxTexture texture, StoredFormat stored)
    {
        return TextureSource.FromStored(texture.Name, stored, SwizzleOf(texture), texture.Width, texture.Height, texture.MipCount, texture.ToRgba8());
    }

    /// <summary>The picture packed, scaled and encoded as the plan says: every mip level in the plan's format.</summary>
    public static (TextureFormat Format, DdsImage Image) Encode(TexturePlan plan, byte[] rgba, int width, int height)
    {
        TextureFormat format = FormatOf(plan.Target.Family) ?? throw new NotSupportedException($"{plan.Target.Family} textures cannot be made from a picture.");
        byte[] packed = Pack(rgba, plan.Packing, plan.Swizzle);
        // The chain is made here, because what its channels hold decides how they are averaged (colour in linear light, masks as stored, normals as vectors made unit length again); the converter then only encodes it.
        MipMode mode = plan.Packing switch
        {
            TexturePacking.Luminance or TexturePacking.LuminanceAlpha => MipMode.Data,
            TexturePacking.NormalXY => MipMode.NormalXY,
            TexturePacking.NormalXA => MipMode.NormalXA,
            _ when plan.IsNormalMap => MipMode.NormalXYZ,
            _ => plan.Swizzle.Contains('A') ? MipMode.ColourAlpha : MipMode.Colour,
        };
        List<byte[]> chain = MipChain.Build(packed, width, height, plan.Width, plan.Height, plan.Mips, mode, plan.LinearLight);
        DdsImage source = new(plan.Width, plan.Height, TextureFormat.Rgba8, chain);
        List<byte[]> levels = TextureConverter.Convert(source, format, plan.Width, plan.Height, plan.Mips);
        return (format, new DdsImage(plan.Width, plan.Height, format, levels, plan.Target.Srgb));
    }

    // The picture's pixels laid out for what the encoder reads of each format: its red for a one-channel format, red and green for two, all four otherwise.
    private static byte[] Pack(byte[] rgba, TexturePacking packing, string swizzle)
    {
        byte[] result = new byte[rgba.Length];
        bool keepAlpha = swizzle.Contains('A');
        for (int i = 0; i < rgba.Length; i += 4)
        {
            byte r = rgba[i], g = rgba[i + 1], b = rgba[i + 2], a = rgba[i + 3];
            switch (packing)
            {
                case TexturePacking.Luminance:
                    byte light = Brightness(r, g, b);
                    (result[i], result[i + 1], result[i + 2], result[i + 3]) = (light, light, light, 255);
                    break;
                case TexturePacking.LuminanceAlpha:
                    (result[i], result[i + 1], result[i + 2], result[i + 3]) = (Brightness(r, g, b), a, 0, 255);
                    break;
                case TexturePacking.NormalXY:
                    (result[i], result[i + 1], result[i + 2], result[i + 3]) = (r, g, 0, 255);
                    break;
                case TexturePacking.NormalXA:
                    // X in red and Y in alpha, with the other two repeating X, which the ASTC two-channel endpoint modes code cheaply.
                    (result[i], result[i + 1], result[i + 2], result[i + 3]) = (r, r, r, g);
                    break;
                default:
                    (result[i], result[i + 1], result[i + 2], result[i + 3]) = (r, g, b, keepAlpha ? a : (byte)255);
                    break;
            }
        }

        return result;
    }

    private static byte Brightness(byte r, byte g, byte b) => (byte)Math.Clamp((int)Math.Round(0.299 * r + 0.587 * g + 0.114 * b), 0, 255);

    private static ChannelType Channel(char letter) => letter switch
    {
        'R' => ChannelType.Red,
        'G' => ChannelType.Green,
        'B' => ChannelType.Blue,
        'A' => ChannelType.Alpha,
        '1' => ChannelType.One,
        _ => ChannelType.Zero,
    };

    private static char Letter(ChannelType channel) => channel switch
    {
        ChannelType.Red => 'R',
        ChannelType.Green => 'G',
        ChannelType.Blue => 'B',
        ChannelType.Alpha => 'A',
        ChannelType.One => '1',
        _ => '0',
    };
}
