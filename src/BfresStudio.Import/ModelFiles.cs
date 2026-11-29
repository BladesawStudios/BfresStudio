using Yaz0Sharp;
using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>Reads a model file's bytes, undoing the game's compression when the file has it: zstd, the mesh codec, or Yaz0.</summary>
/// <remarks>
/// A compressed file (`.zs`) needs the dictionaries in a game's `Pack/ZsDic.pack.zs`. The folder above the file that holds them is tried first, since those are the file's own game's, and then each
/// configured source folder in turn. Different games give their dictionaries the same ID, so the wrong game's can decompress a file without an error and give wrong bytes: a BFRES or BNTX file is only
/// taken as decompressed when it starts as one. A folder that fails is skipped without an error, and only when all do is one raised. A Yaz0 file (Breath of the Wild's `.sbfres`) needs nothing. A plain
/// file is returned as it is.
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
        foreach (string source in RomfsFoldersAbove(path).Concat(sources))
            if (tried.Add(Path.TrimEndingDirectorySeparator(source)) && TryDecompress(data, path, source) is { } result && StartsAsNamed(result, path)) return result;
        throw new InvalidDataException($"{Path.GetFileName(path)} is compressed and none of your romfs paths can open it. Add the game's romfs folder in Preferences > Game.");
    }

    /// <summary>True for a Tears of the Kingdom model in the game's mesh codec (<c>.bfres.mc</c>), which needs no dictionary.</summary>
    public static bool IsMeshCodec(string path) => path.EndsWith(".mc", StringComparison.OrdinalIgnoreCase);

    public static byte[] UnpackMc(byte[] data, string path) =>
        McSharp.MeshCodec.DecompressMc(data, out McSharp.McStatus status) ?? throw new InvalidDataException($"{Path.GetFileName(path)} could not be unpacked from the mesh codec ({status}).");

    /// <summary>A model file of a game's romfs, by its path inside the romfs, as plain BFRES bytes: mesh-codec files are unpacked and zstd files decompressed with the game's dictionaries.</summary>
    public static byte[] ReadModel(string romfs, string relative, ZsDic? dictionaries)
    {
        string path = Path.Combine(romfs, relative);
        byte[] data = File.ReadAllBytes(path);
        if (IsMeshCodec(path)) return UnpackMc(data, path);
        if (Yaz0.IsCompressed(data)) return Yaz0.Decompress(data);
        return ZsDic.IsCompressed(data) ? (dictionaries ?? throw new InvalidDataException("Decompressing needs the game's dictionaries.")).Decompress(data, path) : data;
    }

    /// <summary>The nearest folder at or above the file that holds Pack/ZsDic.pack.zs, or null.</summary>
    public static string? FindRomfs(string path) => RomfsFoldersAbove(path).FirstOrDefault();

    public static bool HasDictionaries(string folder) => File.Exists(Path.Combine(folder, "Pack", "ZsDic.pack.zs"));

    private static IEnumerable<string> RomfsFoldersAbove(string path)
    {
        for (DirectoryInfo? dir = new(Path.GetDirectoryName(Path.GetFullPath(path))!); dir is not null; dir = dir.Parent)
            if (HasDictionaries(dir.FullName))
            {
                yield return dir.FullName;
                yield break;
            }
    }

    // False only for a file whose name says it is a BFRES or a BNTX and whose bytes do not start as one.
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
