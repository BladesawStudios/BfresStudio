using BfShaderSharp.Errors;
using BfShaderSharp.Pack.Records;
using BfresSharp.Model;
using BntxSharp;
using TexSharp;
using TxtgSharp;
using OwlRenderingSharp.Content.Textures;

namespace BfresStudio.Import;

/// <summary>Lists the textures a BFRES file carries in its embedded BNTX files and decodes the ones asked for.</summary>
/// <remarks>
/// Every texture is described, but only those named in <c>wanted</c> are deswizzled and decoded, since that is the slow part. Decoding is Owl's <see cref="TextureDecoding"/>: block-compressed
/// formats the GPU reads are passed through and the rest become RGBA8. A texture that cannot be read (an array, a cube, an unknown format) is described but has no image.
/// A resolved file holding one texture of another name is the stand-in the game keeps for the name asked for, as Ocarina of Time does for its duplicates, and is listed by that name.
/// </remarks>
public static class TextureLoader
{
    public static (List<TextureInfo> Infos, List<TextureImage> Images) Load(ResFile file, IReadOnlySet<string> wanted, Func<string, byte[]?>? resolver = null)
    {
        List<TextureInfo> infos = [];
        List<TextureImage> images = [];
        foreach (var external in file.ExternalFiles)
        {
            if (!BntxFile.IsBntx(external.Value.Data.Span)) continue;
            BntxFile bntx;
            try { bntx = BntxFile.Load(external.Value.Data.Span); }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or NotSupportedException or IndexOutOfRangeException) { continue; }
            foreach (BntxTexture texture in bntx.Textures)
            {
                infos.Add(Describe(texture));
                if (wanted.Contains(texture.Name) && images.All(i => i.Name != texture.Name) && Decode(texture) is { } image) images.Add(image);
            }
        }

        // A wanted texture the file does not carry is read from its own file in the game's Tex folder, when a resolver is given.
        if (resolver is not null)
            foreach (string name in wanted.Where(w => images.All(i => i.Name != w) && infos.All(i => i.Name != w)))
            {
                byte[]? data;
                try { data = resolver(name); }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { continue; }
                if (data is null) continue;
                // Tears of the Kingdom keeps the textures a model shares in its TexToGo folder as TXTG files.
                if (DecodeTxtg(name, data) is { } shared)
                {
                    infos.Add(shared.Info);
                    images.Add(shared.Image);
                    continue;
                }

                if (BntxFile.IsBntx(data)) AddShared(name, data, wanted, infos, images);
            }

        return (infos, images);
    }

    // The textures a file of the Tex folder gives: the one asked for, which a file of a single texture may hold under its stand-in's name, and any other that is wanted.
    private static void AddShared(string name, byte[] data, IReadOnlySet<string> wanted, List<TextureInfo> infos, List<TextureImage> images)
    {
        try
        {
            IReadOnlyList<BntxTexture> held = [.. BntxFile.Load(data).Textures];
            foreach (BntxTexture texture in held.Where(t => held.Count == 1 || t.Name == name || wanted.Contains(t.Name)))
            {
                string listed = held.Count == 1 ? name : texture.Name;
                infos.Add(Describe(texture, shared: true) with { Name = listed });
                if (images.All(i => i.Name != listed) && Decode(texture) is { } image) images.Add(image with { Name = listed });
            }
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or NotSupportedException or IndexOutOfRangeException) { }
    }

    // A texture of the game's Tex folder is not in the file, so its format cannot be changed from here.
    internal static TextureInfo Describe(BntxTexture texture, bool shared = false)
    {
        StoredFormat? stored = TextureBaker.StoredFormatOf(texture);
        return new(texture.Name, texture.Format.ToString(), texture.Width, texture.Height, texture.Depth, texture.ArrayLength, texture.MipCount, shared, shared ? null : stored)
        {
            Layout = stored is { } format ? new StoredLayout(format, TextureBaker.SwizzleOf(texture)) : null,
        };
    }

    // The selectors of a TXTG are numbers: 0 to 3 are R, G, B and A, 4 is zero and 5 is one.
    private static StoredLayout? LayoutOf(TxtgFile file)
    {
        if (!file.TryGetTextureFormat(out TextureFormat format, out bool srgb) || TextureBaker.FamilyOf(format) is not { } family) return null;
        var (red, green, blue, alpha) = file.ChannelSelectors;
        return new StoredLayout(new StoredFormat(family, srgb), new string([.. new[] { red, green, blue, alpha }.Select(selector => "RGBA01"[selector])]));
    }

    // A TXTG file as an image and its description, or null when the bytes are not a TXTG the decoder reads (an array or a cube is described by the file but has no image here).
    private static (TextureInfo Info, TextureImage Image)? DecodeTxtg(string name, byte[] data)
    {
        try
        {
            TxtgFile file = TxtgFile.FromBytes(data);
            TextureInfo info = new(name, file.FormatName, file.Width, file.Height, 1, file.LayerCount, file.MipCount, Shared: true) { Layout = LayoutOf(file) };
            if (file.LayerCount > 1 || file.MipCount == 0) return null;
            List<byte[]> levels = [];
            for (int mip = 0; mip < file.MipCount; mip++) levels.Add(file.Render(0, mip));
            // Red, green, blue and alpha in the channel types the decoder gives an ordinary texture; the swizzle is already applied in the pixels.
            uint channels = 2u | 3u << 8 | 4u << 16 | 5u << 24;
            ChannelMap map = file.GetChannelMap();
            TextureImage image = new(name, file.Width, file.Height, file.Format.IsSrgb() ? PixelEncoding.Rgba8Srgb : PixelEncoding.Rgba8, levels, channels)
            {
                Linear = file.Format is TxtgFormat.Bc4Unorm or TxtgFormat.Bc5Unorm,
                // The decoder rebuilds blue for exactly these.
                RebuiltBlue = file.Format == TxtgFormat.Bc5Unorm && map.IsTangentNormal ? map.Blue == ChannelSource.One ? 1 : 0 : null,
            };
            return (info, image);
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or NotSupportedException or IndexOutOfRangeException or InvalidOperationException)
        {
            return null;
        }
    }

    internal static TextureImage? Decode(BntxTexture texture)
    {
        try
        {
            if (texture.ArrayLength > 1 || texture.Depth > 1 || texture.MipCount == 0) return null;
            List<uint> sizes = [];
            using MemoryStream levels = new();
            for (int mip = 0; mip < texture.MipCount; mip++)
            {
                byte[] bytes = texture.GetDeswizzledData(mip);
                levels.Write(bytes);
                sizes.Add((uint)bytes.Length);
            }

            uint channels = 0;
            for (int i = 0; i < 4; i++) channels |= (uint)((byte)(texture.ChannelTypes.Length > i ? texture.ChannelTypes[i] : (ChannelType)(2 + i)) & 0xFF) << (8 * i);
            TextureRecord record = new(default, 0, (uint)texture.Format, texture.Width, texture.Height, texture.Depth, texture.ArrayLength, texture.MipCount, TextureStorage.Linear, sizes, channels);
            DecodedTexture decoded = TextureDecoding.Decode(record, levels.GetBuffer().AsSpan(0, (int)levels.Length));
            PixelEncoding encoding = Enum.Parse<PixelEncoding>(decoded.Encoding.ToString());
            bool linear = encoding is PixelEncoding.Bc4 or PixelEncoding.Bc4Snorm or PixelEncoding.Bc5 or PixelEncoding.Bc5Snorm;
            return new TextureImage(texture.Name, decoded.Width, decoded.Height, encoding, decoded.Levels, decoded.Channels) { Linear = linear };
        }
        catch (Exception e) when (e is BfShaderUnsupportedException or BfShaderFormatException or ArgumentException or InvalidDataException or IndexOutOfRangeException or NotSupportedException)
        {
            return null;
        }
    }
}
