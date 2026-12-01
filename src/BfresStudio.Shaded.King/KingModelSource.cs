using System.Security.Cryptography;
using System.Text;

namespace BfresStudio.Shaded.King;

/// <summary>Where the King renderer's prepared models live and what a model is called in them.</summary>
/// <remarks>
/// Everything is derived from the user's own romfs and kept in their application data folder; nothing of the game is shipped. A model is prepared from the file as it is now, written plain
/// beside the cache and named by the file's name and a hash of its bytes and of its mod's texture files, so reopening an unchanged model reuses what was prepared and a changed one is prepared on its own.
/// </remarks>
internal static class KingModelSource
{
    /// <summary>The cache of a game. Each game has its own: the system pack holds that game's programs and deferred passes, so one game's cannot stand in for another's.</summary>
    public static string Cache(ShadedGame game) => Path.Combine(BfShaderSharp.RenderCache.Folder("king", 3), game == ShadedGame.Botw ? "botw" : "totk");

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

    // The name a model is prepared under. mod is the folder of the mod it is in, whose texture files preparing reads, or null.
    public static string NameOf(string path, byte[] plain, string? mod)
    {
        byte[] textures = mod is null ? [] : Encoding.UTF8.GetBytes(string.Join('|', TextureFilesOf(mod)));
        return $"{StemOf(path)}-{Convert.ToHexString(SHA256.HashData([.. plain, .. textures]))[..12]}";
    }

    // Writes the plain model bytes under the name the renderer prepares them as, and returns the file.
    public static string Write(ShadedGame game, string name, byte[] plain)
    {
        string sources = Path.Combine(Cache(game), "sources");
        Directory.CreateDirectory(sources);
        string file = Path.Combine(sources, name + ".bfres");
        if (!File.Exists(file)) File.WriteAllBytes(file, plain);
        return file;
    }

    // Each texture file of a mod with its size and time, which tell one that was saved again.
    private static IEnumerable<string> TextureFilesOf(string mod) =>
        new[] { ("Tex", "*"), ("TexToGo", "*"), ("Model", "*.Tex*.sbfres"), ("Pack", "TitleBG.pack"), ("Pack", "Bootup_Graphics.pack") }
            .Select(place => (Folder: new DirectoryInfo(Path.Combine(mod, place.Item1)), Pattern: place.Item2))
            .Where(place => place.Folder.Exists)
            .SelectMany(place => place.Folder.EnumerateFiles(place.Pattern))
            .Select(file => $"{file.FullName}:{file.Length}:{file.LastWriteTimeUtc.Ticks}")
            .Order(StringComparer.Ordinal);
}
