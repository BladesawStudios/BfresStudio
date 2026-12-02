using BntxSharp;
using TxtgSharp;

namespace BfresStudio.Import;

/// <summary>Reads a texture the model file does not carry back out of the texture file that holds it.</summary>
/// <remarks>
/// That file is the BNTX held for the save where the texture was added or replaced here, else the game's own BNTX or TXTG. A file of one texture may hold it under a stand-in name.
/// </remarks>
internal static class GameTexture
{
    public static bool Readable(TextureInfo info) => info.Shared && (info.Held ?? info.Original) is not null;

    // The picture the file stores, for encoding it again.
    public static TextureSource Source(TextureInfo info, StoredFormat stored)
    {
        byte[] file = Bytes(info);
        if (BntxFile.IsBntx(file))
        {
            BntxTexture texture = In(file, info.Name);
            return TextureSource.FromStored(info.Name, stored, TextureBaker.SwizzleOf(texture), texture.Width, texture.Height, texture.MipCount, texture.ToRgba8());
        }

        TxtgFile txtg = TxtgFile.FromBytes(file);
        string swizzle = info.Layout?.Swizzle ?? throw new NotSupportedException($"{txtg.FormatName} textures cannot be encoded again.");
        return TextureSource.FromStored(info.Name, stored, swizzle, txtg.Width, txtg.Height, txtg.MipCount, txtg.ToRgba8());
    }

    public static byte[] Image(TextureInfo info, ImageFileKind kind, int layer = 0)
    {
        byte[] file = Bytes(info);
        if (BntxFile.IsBntx(file)) return TextureImages.One(In(file, info.Name), kind, layer);
        TxtgFile txtg = TxtgFile.FromBytes(file);
        return kind switch
        {
            ImageFileKind.Png => txtg.ToPng(layer),
            ImageFileKind.PngStored => TexSharp.PngWriter.Encode(txtg.ToRgba8(layer), txtg.Width, txtg.Height),
            _ => txtg.ToDds(layer).ToBytes(),
        };
    }

    internal static byte[] Bytes(TextureInfo info) => info.Held ?? info.Original ?? throw new NotSupportedException($"There is no texture file to read \"{info.Name}\" from.");

    internal static BntxTexture In(byte[] bntx, string name)
    {
        IReadOnlyList<BntxTexture> held = [.. BntxFile.Load(bntx).Textures];
        return held.FirstOrDefault(t => t.Name == name) ?? (held.Count == 1 ? held[0] : throw new InvalidDataException($"\"{name}\" is not in its texture file."));
    }
}
