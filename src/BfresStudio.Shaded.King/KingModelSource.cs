using System.Security.Cryptography;

namespace BfresStudio.Shaded.King;

/// <summary>Where the King renderer's prepared models live and what a model is called in them.</summary>
/// <remarks>
/// Everything is derived from the user's own romfs and kept in their application data folder; nothing of the game is shipped. A model is prepared from the file as it is now, written plain
/// beside the cache and named by the file's name and the hash of its bytes, so reopening an unchanged file reuses what was prepared and an edited file is prepared on its own.
/// </remarks>
internal static class KingModelSource
{
    public static string Cache => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BfresStudio", "game", "king");

    public static string Sources => Path.Combine(Cache, "sources");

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

    // Writes the plain model bytes under the name the renderer prepares them as, and returns that name and the file.
    public static (string Name, string File) Write(string path, byte[] plain)
    {
        string name = $"{StemOf(path)}-{Convert.ToHexString(SHA256.HashData(plain))[..12]}";
        Directory.CreateDirectory(Sources);
        string file = Path.Combine(Sources, name + ".bfres");
        if (!File.Exists(file)) File.WriteAllBytes(file, plain);
        return (name, file);
    }
}
