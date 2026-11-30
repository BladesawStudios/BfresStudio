using System.Text.Json.Nodes;
using TexSharp;

namespace BfresStudio.Import;

/// <summary>Writes a model's materials into a glTF file, each with the picture of its colour texture.</summary>
/// <remarks>
/// The materials keep their names and their order. The colour texture is the one the textured view would show, stored once as a PNG however many materials use it. A texture whose picture the document
/// does not hold, or holds in a form that cannot be unpacked, is left out.
/// </remarks>
internal static class GltfMaterialWriter
{
    public static void Write(GltfBuilder builder, JsonObject root, ModelDocument document, ModelData model, bool textures)
    {
        if (model.Materials.Count == 0) return;
        JsonArray materials = [], images = [], sources = [];
        Dictionary<string, int?> pictures = new(StringComparer.Ordinal);
        foreach (MaterialData material in model.Materials)
        {
            JsonObject surface = new() { ["metallicFactor"] = 0f, ["roughnessFactor"] = 1f };
            if (textures && AlbedoPicker.Pick(material) is { } name)
            {
                if (!pictures.TryGetValue(name, out int? texture))
                {
                    if (document.Images?.FirstOrDefault(i => i.Name == name) is { } image && Png(image) is { } png)
                    {
                        images.Add(new JsonObject { ["name"] = name, ["mimeType"] = "image/png", ["bufferView"] = builder.View(png) });
                        sources.Add(new JsonObject { ["source"] = images.Count - 1 });
                        texture = sources.Count - 1;
                    }

                    pictures[name] = texture;
                }

                if (texture is { } index) surface["baseColorTexture"] = new JsonObject { ["index"] = index };
            }

            JsonObject written = new() { ["name"] = material.Name, ["pbrMetallicRoughness"] = surface };
            if (material.AlphaClip is { } clip) (written["alphaMode"], written["alphaCutoff"]) = ("MASK", Math.Clamp(clip.Reference, 0f, 1f));
            else if (material.Blend != MaterialBlend.Opaque) written["alphaMode"] = "BLEND";
            materials.Add(written);
        }

        root["materials"] = materials;
        if (images.Count > 0) (root["images"], root["textures"]) = (images, sources);
    }

    // The largest level of a texture as a PNG, its channels taken from where the texture says they are.
    private static byte[]? Png(TextureImage image)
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

            return PngWriter.Encode(swizzled, image.Width, image.Height);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or InvalidDataException or IndexOutOfRangeException) { return null; }
    }
}
