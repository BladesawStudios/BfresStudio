using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>Reads a model file's bytes, undoing the game's zstd compression when the file has it.</summary>
/// <remarks>
/// A compressed file (`.zs`) needs the dictionaries in a game's `Pack/ZsDic.pack.zs`. Each configured source folder is tried in turn and the first whose dictionaries decompress the file wins; a
/// source that fails is skipped without an error. When none works, the folder above the file that holds the dictionaries is tried the same way, so a model opened from inside a dump still opens.
/// Only when that also fails is an error raised. A plain file is returned as it is.
/// </remarks>
public static class ModelFiles
{
    public static byte[] ReadBytes(string path, IEnumerable<string> sources)
    {
        byte[] data = File.ReadAllBytes(path);
        if (!ZsDic.IsCompressed(data)) return data;
        HashSet<string> tried = new(StringComparer.OrdinalIgnoreCase);
        foreach (string source in sources.Concat(RomfsFoldersAbove(path)))
            if (tried.Add(Path.TrimEndingDirectorySeparator(source)) && TryDecompress(data, path, source) is { } result) return result;
        throw new InvalidDataException($"{Path.GetFileName(path)} is compressed and none of the dictionary sources can open it. Add the game's romfs folder in Preferences > Game.");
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
