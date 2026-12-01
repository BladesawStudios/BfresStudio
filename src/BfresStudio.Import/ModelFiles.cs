using Yaz0Sharp;
using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>Reads a model file's bytes, undoing the game's compression when the file has it: zstd, the mesh codec, or Yaz0.</summary>
/// <remarks>
/// <c>.zs</c> files need the dictionaries in a game's <c>Pack/ZsDic.pack.zs</c>, tried from the folder above the file first, then each source folder. Games share dictionary IDs, so the wrong one can
/// decompress to garbage without an error: BFRES and BNTX results must start as one. Yaz0 (<c>.sbfres</c>) needs no dictionary.
/// </remarks>
public static class ModelFiles
{
    public static byte[] ReadBytes(string path, IEnumerable<string> sources)
    {
        byte[] data = File.ReadAllBytes(path);
        if (IsMeshCodec(path)) return UnpackMc(data, path);
        if (Yaz0.IsCompressed(data)) return Yaz0.Decompress(data);
        if (!ZsDic.IsCompressed(data)) return data;
        HashSet<string> tried = new(StringComparer.OrdinalIgnoreCase);
        foreach (string source in (FindRomfs(path) is { } own ? new[] { own } : []).Concat(sources))
            if (tried.Add(Path.TrimEndingDirectorySeparator(source)) && TryDecompress(data, path, source) is { } result && StartsAsNamed(result, path)) return result;
        throw new InvalidDataException($"{Path.GetFileName(path)} is compressed and none of your romfs paths can open it. Add the game's romfs folder in Preferences > Game.");
    }

    // Mesh codec models need no dictionary.
    public static bool IsMeshCodec(string path) => path.EndsWith(".mc", StringComparison.OrdinalIgnoreCase);

    public static byte[] UnpackMc(byte[] data, string path) =>
        McSharp.MeshCodec.DecompressMc(data, out McSharp.McStatus status) ?? throw new InvalidDataException($"{Path.GetFileName(path)} could not be unpacked from the mesh codec ({status}).");

    // Unpacks mesh codec and zstd to plain BFRES.
    public static byte[] ReadModel(string romfs, string relative, ZsDic? dictionaries)
    {
        string path = Path.Combine(romfs, relative);
        byte[] data = File.ReadAllBytes(path);
        if (IsMeshCodec(path)) return UnpackMc(data, path);
        if (Yaz0.IsCompressed(data)) return Yaz0.Decompress(data);
        return ZsDic.IsCompressed(data) ? (dictionaries ?? throw new InvalidDataException("Decompressing needs the game's dictionaries.")).Decompress(data, path) : data;
    }

    // Null when no folder above has ZsDic.pack.zs.
    public static string? FindRomfs(string path) => Folders.Above(path).Select(dir => dir.FullName).FirstOrDefault(HasDictionaries);

    public static bool HasDictionaries(string folder) => File.Exists(Path.Combine(folder, "Pack", "ZsDic.pack.zs"));

    // False only for BFRES or BNTX names with the wrong magic.
    private static bool StartsAsNamed(ReadOnlySpan<byte> data, string path)
    {
        if (path.EndsWith(".bfres.zs", StringComparison.OrdinalIgnoreCase)) return data.StartsWith("FRES"u8);
        return !path.EndsWith(".bntx.zs", StringComparison.OrdinalIgnoreCase) || data.StartsWith("BNTX"u8);
    }

    private static byte[]? TryDecompress(byte[] data, string path, string folder)
    {
        try
        {
            if (!HasDictionaries(folder)) return null;
            using ZsDic dictionaries = ZsDic.FromRomfs(folder);
            return dictionaries.Decompress(data, path);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null;
        }
    }
}
