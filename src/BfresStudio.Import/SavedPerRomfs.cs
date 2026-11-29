using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BfresStudio.Import;

/// <summary>What the studio has worked out from a game's files and keeps for the next start, as JSON in its application folder, one file of each kind for each romfs.</summary>
/// <remarks>Keeping it and reading it back are best effort: what cannot be read is worked out again, and what cannot be written is worked out again next time.</remarks>
internal static class SavedPerRomfs
{
    public static string PathOf(string kind, string romfs)
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BfresStudio");
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(romfs).ToLowerInvariant())))[..12];
        return Path.Combine(folder, $"{kind}-{key}.json");
    }

    public static T? Load<T>(string path) where T : class
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) : null; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    public static void Save<T>(string path, T value)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(value));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
