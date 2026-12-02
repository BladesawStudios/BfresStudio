using System.Text.Json.Nodes;
using TexSharp;

namespace BfresStudio.Import;

/// <summary>The pictures of a glTF file's materials: each texture of the document written once as a PNG, however many slots use it.</summary>
/// <remarks>
/// A picture is the texture's top mip with its channel sources applied, and nothing else about it is changed. A normal map stored with two channels gets its blue back, which glTF reads and the game
/// works out for itself. A texture whose picture the document does not hold, or holds in a form that cannot be unpacked, has none.
/// </remarks>
internal sealed class GltfPictures(GltfBuilder builder, ModelDocument document)
{
    private readonly Dictionary<(string Name, bool Normal), int?> _made = [];

    public JsonArray Images { get; } = [];

    public JsonArray Textures { get; } = [];

    public int? Texture(string name, bool normal)
    {
        if (_made.TryGetValue((name, normal), out int? known)) return known;
        int? texture = null;
        if (document.Images?.FirstOrDefault(i => i.Name == name) is { } image && Png(image, normal) is { } png)
        {
            Images.Add(new JsonObject { ["name"] = name, ["mimeType"] = "image/png", ["bufferView"] = builder.View(png) });
            Textures.Add(new JsonObject { ["source"] = Images.Count - 1 });
            texture = Textures.Count - 1;
        }

        return _made[(name, normal)] = texture;
    }

    private static byte[]? Png(TextureImage image, bool normal)
    {
        if (image.Levels.Count == 0) return null;
        (TextureFormat format, bool signed) = image.Encoding switch
        {
            PixelEncoding.Bc1 or PixelEncoding.Bc1Srgb => (TextureFormat.Bc1, false),
            PixelEncoding.Bc2 or PixelEncoding.Bc2Srgb => (TextureFormat.Bc2, false),
            PixelEncoding.Bc3 or PixelEncoding.Bc3Srgb => (TextureFormat.Bc3, false),
            PixelEncoding.Bc4 => (TextureFormat.Bc4, false),
            PixelEncoding.Bc4Snorm => (TextureFormat.Bc4, true),
            PixelEncoding.Bc5 => (TextureFormat.Bc5, false),
            PixelEncoding.Bc5Snorm => (TextureFormat.Bc5, true),
            PixelEncoding.Bc7 or PixelEncoding.Bc7Srgb => (TextureFormat.Bc7, false),
            _ => (TextureFormat.Rgba8, false),
        };
        try
        {
            byte[] pixels = TextureDecoder.ToRgba8(format, image.Levels[0], image.Width, image.Height, signed);
            byte[] swizzled = new byte[pixels.Length];
            for (int at = 0; at + 3 < pixels.Length; at += 4)
                for (int c = 0; c < 4; c++)
                {
                    uint source = (image.Channels >> (c * 8)) & 0xFF;
                    swizzled[at + c] = source switch { 0 => 0, 1 => 255, <= 5 => pixels[at + (int)source - 2], _ => pixels[at + c] };
                }

            if (normal && Lacks(image, format)) RebuildBlue(swizzled);
            return PngWriter.Encode(swizzled, image.Width, image.Height);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or InvalidDataException or IndexOutOfRangeException) { return null; }
    }

    // Two channel normals, and ones whose blue is a constant.
    private static bool Lacks(TextureImage image, TextureFormat format)
    {
        uint blue = (image.Channels >> 16) & 0xFF;
        return format == TextureFormat.Bc5 || blue <= 1;
    }

    private static void RebuildBlue(byte[] rgba)
    {
        for (int at = 0; at + 3 < rgba.Length; at += 4)
        {
            float x = rgba[at] / 127.5f - 1f, y = rgba[at + 1] / 127.5f - 1f;
            float z = MathF.Sqrt(MathF.Max(0f, 1f - x * x - y * y));
            rgba[at + 2] = (byte)Math.Clamp((int)MathF.Round((z * 0.5f + 0.5f) * 255f), 0, 255);
        }
    }
}
