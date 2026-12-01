namespace BfresStudio;

/// <summary>Works out which game a file belongs to from what the file says about itself, so the texture and material habits follow without being asked.</summary>
/// <remarks>
/// A Switch 2 BFRES is OoT's and a Switch one TotK's, with the folder layout settling shared platforms (<c>.bfres.mc</c> and <c>TexToGo</c> are TotK's; <c>Model/*.bfres.zs</c> beside a <c>Tex</c>
/// folder of <c>.bntx.zs</c> is OoT's). With no mark the platform decides, and a preference overrides all.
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

    public static TextureGame? Detect(string file, string platform)
    {
        if (platform == "Switch2") return TextureGame.Oot;
        string path = file.Replace('\\', '/');
        if (path.EndsWith(".bfres.mc", StringComparison.OrdinalIgnoreCase) || path.Contains("/Pack/Actor/", StringComparison.OrdinalIgnoreCase) || path.Contains("/TexToGo/", StringComparison.OrdinalIgnoreCase)) return TextureGame.Totk;
        if (path.EndsWith(".sbfres", StringComparison.OrdinalIgnoreCase) || InBotwRomfs(file)) return TextureGame.Botw;
        return platform == "Switch" ? TextureGame.Totk : null;
    }

    private static bool InBotwRomfs(string path)
    {
        try
        {
            if (Folders.Above(path).Any(dir => File.Exists(Path.Combine(dir.FullName, "Pack", "Bootup.pack")))) return true;
        }
        catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException) { }
        return false;
    }
}
