using BntxSharp;
using TexSharp;
using TxtgSharp;

namespace BfresStudio.Import;

/// <summary>Makes standalone texture files from pictures.</summary>
/// <remarks>Tears of the Kingdom takes a TXTG (TexToGo) and Ocarina of Time a BNTX (Tex), in the format planned for the name.</remarks>
public static class TextureExport
{
    // A TXTG for Tears of the Kingdom, unless the bytes are a BNTX, which it keeps its cube maps and volumes in.
    public static string FileName(TextureGame game, string name, byte[]? bytes = null) => game == TextureGame.Totk && (bytes is null || !BntxFile.IsBntx(bytes)) ? name + ".txtg" : name + ".bntx";

    public static byte[] Make(TextureGame game, string name, TexturePlan plan, byte[] rgba, int width, int height) =>
        game == TextureGame.Totk ? Txtg(plan, rgba, width, height) : Bntx(name, plan, rgba, width, height);

    public static byte[] Bntx(string name, TexturePlan plan, byte[] rgba, int width, int height)
    {
        BntxFile file = new() { Name = name };
        file.Textures.Add(TextureBaker.Bake(name, plan, rgba, width, height));
        return file.Save();
    }

    public static byte[] Txtg(TexturePlan plan, byte[] rgba, int width, int height)
    {
        (TextureFormat format, DdsImage dds) = TextureBaker.Encode(plan, rgba, width, height);
        if (!TxtgFormats.TryFromTextureFormat(format, plan.Target.Srgb, out TxtgFormat txtgFormat, out TxtgBlockInfo block))
            throw new NotSupportedException($"{plan.Target.Family} cannot be stored in a TXTG.");
        List<TxtgSurfaceData> surfaces = [.. dds.Mips.Select((data, mip) => new TxtgSurfaceData(0, mip, data))];
        byte[] bytes = TxtgFile.Create(plan.Width, plan.Height, txtgFormat, surfaces, block).ToBytes();
        // 0 to 3 are RGBA, 4 is zero, 5 is one.
        for (int i = 0; i < 4; i++) bytes[0x14 + i] = plan.Swizzle[i] switch { 'R' => 0, 'G' => 1, 'B' => 2, 'A' => 3, '0' => 4, _ => 5 };
        return bytes;
    }
}
