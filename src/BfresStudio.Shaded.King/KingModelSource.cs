using System.Security.Cryptography;

namespace BfresStudio.Shaded.King;

/// <summary>Where the King renderer's prepared models live and what a model is called in them.</summary>
/// <remarks>
/// Everything is derived from the user's own romfs and kept in their application data folder; nothing of the game is shipped. A model is prepared from the file as it is now, written plain
/// beside the cache and named by the file's name and the hash of its bytes, so reopening an unchanged file reuses what was prepared and an edited file is prepared on its own.
/// </remarks>
internal static class KingModelSource
{
    /// <summary>The cache of a game. Each game has its own: the system pack holds that game's programs and deferred passes, so one game's cannot stand in for another's.</summary>
    public static string Cache(ShadedGame game) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BfresStudio", "game", "king", game == ShadedGame.Botw ? "botw" : "totk");

    // The file name without the compression and container extensions: Enemy_Lizalfos.Lizalfos.bfres.mc is Enemy_Lizalfos.Lizalfos, Animal_Bear.sbfres is Animal_Bear.
    public static string StemOf(string path)
    {
        string name = Path.GetFileName(path);
        foreach (string extension in new[] { ".mc", ".zs" })
            if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) name = name[..^extension.Length];
        foreach (string extension in new[] { ".sbfres", ".bfres" })
            if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) name = name[..^extension.Length];
        return name;
    }

    // Removes what preparing a model made (its pack, its shaders and the plain file it was prepared from), for a preparation that was given up before it finished.
    public static void Discard(ShadedGame game, string name)
    {
        string cache = Cache(game);
        foreach (string path in new[] { Path.Combine(cache, "_packs", name + ".bfap"), Path.Combine(cache, "sources", name + ".bfres") })
            try { File.Delete(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        try { Directory.Delete(Path.Combine(cache, "_packs", name + ".shaders"), true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    // Whether this model has been prepared already.
    public static bool Prepared(ShadedGame game, string name) => File.Exists(Path.Combine(Cache(game), "_packs", name + ".bfap"));

    // Writes the plain model bytes under the name the renderer prepares them as, and returns that name and the file.
    public static (string Name, string File) Write(ShadedGame game, string path, byte[] plain)
    {
        string name = $"{StemOf(path)}-{Convert.ToHexString(SHA256.HashData(plain))[..12]}";
        string sources = Path.Combine(Cache(game), "sources");
        Directory.CreateDirectory(sources);
        string file = Path.Combine(sources, name + ".bfres");
        if (!File.Exists(file)) File.WriteAllBytes(file, plain);
        return (name, file);
    }
}
