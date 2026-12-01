using System.Security.Cryptography;
using System.Text;

namespace BfresStudio.Shaded.King;

/// <summary>Where the King renderer's prepared models live and what a model is called in them.</summary>
/// <remarks>
/// Everything is derived from the user's own romfs and kept in their application data folder; nothing of the game is shipped. A model is prepared from the file as it is now, written plain
/// beside the cache and named by the file's name and a hash of its bytes and of its mod's folder and files, so reopening an unchanged model reuses what was prepared and a changed one is prepared on its own.
/// </remarks>
internal static class KingModelSource
{
    // Per game, as each has its own system pack of programs.
    public static string Cache(ShadedGame game) => Path.Combine(BfShaderSharp.RenderCache.Folder("king", 3), game == ShadedGame.Botw ? "botw" : "totk");

    // Enemy_Lizalfos.Lizalfos.bfres.mc gives Enemy_Lizalfos.Lizalfos.
    public static string StemOf(string path)
    {
        string name = Path.GetFileName(path);
        foreach (string extension in new[] { ".mc", ".zs" })
            if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) name = name[..^extension.Length];
        foreach (string extension in new[] { ".sbfres", ".bfres" })
            if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) name = name[..^extension.Length];
        return name;
    }

    // Removes everything a cancelled preparation made.
    public static void Discard(ShadedGame game, string name)
    {
        string cache = Cache(game);
        foreach (string path in new[] { Path.Combine(cache, "_packs", name + ".bfap"), Path.Combine(cache, "sources", name + ".bfres") })
            try { File.Delete(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        try { Directory.Delete(Path.Combine(cache, "_packs", name + ".shaders"), true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static bool Prepared(ShadedGame game, string name) => File.Exists(Path.Combine(Cache(game), "_packs", name + ".bfap"));

    // The preparer makes a name's files again, over any a session holds, when the mod is not the one it made them with, so no two mods or states of one share a name.
    public static string NameOf(string path, byte[] plain, string? mod)
    {
        byte[] layer = mod is null ? [] : Encoding.UTF8.GetBytes(string.Join('|', FilesOf(mod).Prepend(Path.GetFullPath(mod))));
        return $"{StemOf(path)}-{Convert.ToHexString(SHA256.HashData([.. plain, .. layer]))[..12]}";
    }

    public static string Write(ShadedGame game, string name, byte[] plain)
    {
        string sources = Path.Combine(Cache(game), "sources");
        Directory.CreateDirectory(sources);
        string file = Path.Combine(sources, name + ".bfres");
        if (!File.Exists(file)) File.WriteAllBytes(file, plain);
        return file;
    }

    // Size and time show a re-saved file.
    private static IEnumerable<string> FilesOf(string mod) =>
        new[] { "Model", "Tex", "TexToGo", "Pack" }
            .Select(folder => new DirectoryInfo(Path.Combine(mod, folder)))
            .Where(folder => folder.Exists)
            .SelectMany(folder => folder.EnumerateFiles("*", SearchOption.AllDirectories))
            .Select(file => $"{file.FullName}:{file.Length}:{file.LastWriteTimeUtc.Ticks}")
            .Order(StringComparer.Ordinal);
}
