namespace BfresStudio;

/// <summary>Works out which game a file belongs to from what the file says about itself, so the texture and material habits follow without being asked.</summary>
/// <remarks>
/// Each game is told by its own mark: a Switch 2 BFRES is Ocarina of Time's, a Switch one is Tears of the Kingdom's, and the path settles a file whose platform is shared (the game's own folder layout:
/// <c>.bfres.mc</c> models and <c>TexToGo</c> are TotK's, a <c>Model/*.bfres.zs</c> beside a <c>Tex</c> folder of <c>.bntx.zs</c> is OOT's). A path with no mark falls back to the platform. A preference overrides all of it.
/// </remarks>
public static class GameProfiles
{
    public static string Name(TextureGame game) => game == TextureGame.Totk ? "Tears of the Kingdom" : "Ocarina of Time";

    public static TextureGame? Detect(ModelDocument document)
    {
        if (document.Platform == "Switch2") return TextureGame.Oot;
        string path = document.Path.Replace('\\', '/');
        if (path.EndsWith(".bfres.mc", StringComparison.OrdinalIgnoreCase) || path.Contains("/Pack/Actor/", StringComparison.OrdinalIgnoreCase) || path.Contains("/TexToGo/", StringComparison.OrdinalIgnoreCase)) return TextureGame.Totk;
        return document.Platform == "Switch" ? TextureGame.Totk : null;
    }
}
