using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>Reads a model file's bytes, undoing the game's zstd compression when the file has it.</summary>
/// <remarks>
/// Compressed files (`.zs`) need the dictionaries in the game's `Pack/ZsDic.pack.zs`. They come from the romfs folder in the settings when it has them, and otherwise from the nearest folder above
/// the file that does, so a model opened straight from a dump decompresses without any setup. A plain file is returned as it is.
/// </remarks>
public static class ModelFiles
{
    public static byte[] ReadBytes(string path, string? romfs = null)
    {
        byte[] data = File.ReadAllBytes(path);
        if (!ZsDic.IsCompressed(data)) return data;
        string folder = FindRomfs(path, romfs) ?? throw new InvalidDataException($"{Path.GetFileName(path)} is compressed and needs the game's dictionaries: set the romfs folder in Preferences > Game, or open it from inside the romfs.");
        using ZsDic dictionaries = ZsDic.FromRomfs(folder);
        return dictionaries.Decompress(data, path);
    }

    /// <summary>The romfs folder to use for a file: the configured one when it has the dictionaries, else the nearest folder above the file that does, else null.</summary>
    public static string? FindRomfs(string path, string? configured)
    {
        if (!string.IsNullOrEmpty(configured) && HasDictionaries(configured)) return configured;
        for (DirectoryInfo? dir = new(Path.GetDirectoryName(Path.GetFullPath(path))!); dir is not null; dir = dir.Parent)
            if (HasDictionaries(dir.FullName)) return dir.FullName;
        return null;
    }

    private static bool HasDictionaries(string folder) => File.Exists(Path.Combine(folder, "Pack", "ZsDic.pack.zs"));
}
