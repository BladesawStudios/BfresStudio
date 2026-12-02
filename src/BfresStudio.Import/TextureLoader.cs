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
/// Only <c>wanted</c> textures are decoded, as that is slow. <see cref="TextureDecoding"/> passes GPU formats through and converts the rest to RGBA8; arrays and cubes get the picture of their first layer, volumes of their first slice, and unknown formats none. A
/// single texture under another name is a stand-in (OoT's duplicates) and takes the wanted name.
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
                if (wanted.Contains(texture.Name) && images.All(i => i.Name != texture.Name) && (Decode(texture) ?? LayerImages.First(texture)) is { } image) images.Add(image);
            }
        }

        if (resolver is not null)
            foreach (string name in wanted.Where(w => images.All(i => i.Name != w) && infos.All(i => i.Name != w)))
            {
                byte[]? data;
                try { data = resolver(name); }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { continue; }
                if (data is null) continue;
                if (DecodeTxtg(name, data) is { } shared)
                {
                    infos.Add(shared.Info);
                    if (shared.Image is { } picture) images.Add(picture);
                    continue;
                }

                if (BntxFile.IsBntx(data)) AddShared(name, data, wanted, infos, images);
            }

        return (infos, images);
    }

    // A single-texture file may hold its texture under a stand-in name.
    private static void AddShared(string name, byte[] data, IReadOnlySet<string> wanted, List<TextureInfo> infos, List<TextureImage> images)
    {
        try
        {
            IReadOnlyList<BntxTexture> held = [.. BntxFile.Load(data).Textures];
            foreach (BntxTexture texture in held.Where(t => held.Count == 1 || t.Name == name || wanted.Contains(t.Name)))
            {
                string listed = held.Count == 1 ? name : texture.Name;
                infos.Add(Describe(texture, shared: true) with { Name = listed, Original = data });
                if (images.All(i => i.Name != listed) && (Decode(texture) ?? LayerImages.First(texture)) is { } image) images.Add(image with { Name = listed });
            }
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or NotSupportedException or IndexOutOfRangeException) { }
    }

    internal static TextureInfo Describe(BntxTexture texture, bool shared = false)
    {
        StoredFormat? stored = TextureBaker.StoredFormatOf(texture);
        return new(texture.Name, texture.Format.ToString(), texture.Width, texture.Height, texture.Depth, texture.ArrayLength, texture.MipCount, shared, stored)
        {
            Layout = stored is { } format ? new StoredLayout(format, TextureBaker.SwizzleOf(texture)) : null,
        };
    }

    // 0 to 3 are RGBA, 4 is zero, 5 is one.
    private static StoredLayout? LayoutOf(TxtgFile file)
    {
        if (!file.TryGetTextureFormat(out TextureFormat format, out bool srgb) || TextureBaker.FamilyOf(format) is not { } family) return null;
        var (red, green, blue, alpha) = file.ChannelSelectors;
        return new StoredLayout(new StoredFormat(family, srgb), new string([.. new[] { red, green, blue, alpha }.Select(selector => "RGBA01"[selector])]));
    }

    // An array has the picture of its first layer.
    internal static (TextureInfo Info, TextureImage? Image)? DecodeTxtg(string name, byte[] data)
    {
        try
        {
            TxtgFile file = TxtgFile.FromBytes(data);
            StoredLayout? layout = LayoutOf(file);
            TextureInfo info = new(name, file.FormatName, file.Width, file.Height, 1, file.LayerCount, file.MipCount, Shared: true, layout?.Format) { Layout = layout, Original = data };
            if (file.LayerCount > 1) return (info, LayerImages.Image(name, LayerImages.Of(file, 0)));
            if (file.MipCount == 0) return (info, null);
            List<byte[]> levels = [];
            for (int mip = 0; mip < file.MipCount; mip++) levels.Add(file.Render(0, mip));
            // RGBA, as the swizzle is already applied.
            uint channels = 2u | 3u << 8 | 4u << 16 | 5u << 24;
            ChannelMap map = file.GetChannelMap();
            TextureImage image = new(name, file.Width, file.Height, file.Format.IsSrgb() ? PixelEncoding.Rgba8Srgb : PixelEncoding.Rgba8, levels, channels)
            {
                Linear = file.Format is TxtgFormat.Bc4Unorm or TxtgFormat.Bc5Unorm,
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
