namespace BfresStudio.Import;

/// <summary>Finds the romfs folder of a game dump a model file sits in and tells which game it is.</summary>
/// <remarks>
/// A Tears of the Kingdom or Switch 2 dump holds Pack/ZsDic.pack.zs and a Breath of the Wild dump Pack/Bootup.pack. The Switch 2 game is told apart by its shader archives, which are named for
/// the Switch 2 graphics target (Nin_Ounce_NVN2), where the Switch 1 game's name Nin_NX_NVN.
/// </remarks>
public static class GameFolders
{
    private const string Switch2Target = "Nin_Ounce_NVN2";

    public static bool Is(string folder) => ModelFiles.HasDictionaries(folder) || File.Exists(Path.Combine(folder, "Pack", "Bootup.pack"));

    // The nearest folder at or above the file that is a game's romfs, or null.
    public static string? Find(string path)
    {
        for (DirectoryInfo? dir = new(Path.GetDirectoryName(Path.GetFullPath(path))!); dir is not null; dir = dir.Parent)
            if (Is(dir.FullName)) return dir.FullName;
        return null;
    }

    public static ShadedGame Of(string folder)
    {
        if (ModelFiles.HasDictionaries(folder))
        {
            string shaders = Path.Combine(folder, "Shader");
            bool switch2 = Directory.Exists(shaders) && Directory.EnumerateFiles(shaders, "*" + Switch2Target + "*").Any();
            return switch2 ? ShadedGame.Oot : ShadedGame.Totk;
        }

        return File.Exists(Path.Combine(folder, "Pack", "Bootup.pack")) ? ShadedGame.Botw : ShadedGame.Unknown;
    }
}
