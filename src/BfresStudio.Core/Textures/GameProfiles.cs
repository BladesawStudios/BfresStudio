namespace BfresStudio;

/// <summary>Works out which game a file belongs to from what the file says about itself, so the texture and material habits follow without being asked.</summary>
/// <remarks>
/// Each game is told by its own mark: a Switch 2 BFRES is Ocarina of Time's, a Switch one is Tears of the Kingdom's, and the path settles a file whose platform is shared (the game's own folder layout:
/// <c>.bfres.mc</c> models and <c>TexToGo</c> are TotK's, a <c>Model/*.bfres.zs</c> beside a <c>Tex</c> folder of <c>.bntx.zs</c> is OOT's). A path with no mark falls back to the platform. A preference overrides all of it.
/// </remarks>
public static class GameProfiles
{
    public static string Name(TextureGame game) => game switch
    {
        TextureGame.Totk => "Tears of the Kingdom",
        TextureGame.Botw => "Breath of the Wild",
        _ => "Ocarina of Time",
    };

    public static TextureGame? Detect(ModelDocument document) => Detect(document.Path, document.Platform);

    // The game of a model file by where it is, what it is named and the platform its header gives.
    public static TextureGame? Detect(string file, string platform)
    {
        if (platform == "Switch2") return TextureGame.Oot;
        string path = file.Replace('\\', '/');
        if (path.EndsWith(".bfres.mc", StringComparison.OrdinalIgnoreCase) || path.Contains("/Pack/Actor/", StringComparison.OrdinalIgnoreCase) || path.Contains("/TexToGo/", StringComparison.OrdinalIgnoreCase)) return TextureGame.Totk;
        // A Breath of the Wild model is a Yaz0 .sbfres in a romfs whose Pack folder holds Bootup.pack.
        if (path.EndsWith(".sbfres", StringComparison.OrdinalIgnoreCase) || InBotwRomfs(file)) return TextureGame.Botw;
        return platform == "Switch" ? TextureGame.Totk : null;
    }

    private static bool InBotwRomfs(string path)
    {
        try
        {
            for (DirectoryInfo? dir = new(Path.GetDirectoryName(Path.GetFullPath(path))!); dir is not null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "Pack", "Bootup.pack"))) return true;
        }
        catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException) { }
        return false;
    }
}
