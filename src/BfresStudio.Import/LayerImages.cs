using BntxSharp;
using TexSharp;
using TxtgSharp;

namespace BfresStudio.Import;

/// <summary>The pictures of the layers of array textures and cube maps, and of the slices of volumes, as the textures are meant to be seen.</summary>
internal static class LayerImages
{
    public static ShadedFrame Of(BntxTexture texture, int layer)
    {
        if (!BntxFormats.TryFromBntx((uint)texture.Format, out TextureFormat format, out _, out bool snorm)) throw new NotSupportedException($"Texture '{texture.Name}' has a format that cannot be shown.");
        bool volume = texture.Depth > 1;
        byte[] data = texture.GetDeswizzledData(0, volume ? 0 : layer);
        if (volume)
        {
            int slice = data.Length / texture.Depth;
            data = data.AsSpan(slice * layer, slice).ToArray();
        }

        return new(texture.Width, texture.Height, TextureDecoder.Render(format, data, texture.Width, texture.Height, texture.GetChannelMap(), snorm));
    }

    public static ShadedFrame Of(TxtgFile file, int layer) => new(file.Width, file.Height, file.Render(layer));

    // The viewport's picture of one layer, kept under the name a material slot showing it asks for.
    public static TextureImage Image(string name, ShadedFrame frame) =>
        new(name, frame.Width, frame.Height, PixelEncoding.Rgba8, [frame.Rgba], 2u | 3u << 8 | 4u << 16 | 5u << 24);

    // The first layer, for a texture the viewport has no other picture of; null where it cannot be read.
    public static TextureImage? First(BntxTexture texture)
    {
        try { return Image(texture.Name, Of(texture, 0)); }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException or ArgumentException or InvalidOperationException or IndexOutOfRangeException) { return null; }
    }
}
