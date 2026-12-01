using BfresSharp.Container;

namespace BfresStudio.Import;

/// <summary>Finds the romfs folder of a game dump a model file sits in and tells which game it is.</summary>
/// <remarks>
/// A dump holds System/RegionLangMask.txt beside Pack/ZsDic.pack.zs (Tears of the Kingdom and the Switch 2 game) or Pack/Bootup.pack (Breath of the Wild). Mods ship either pack but not that file. The
/// Switch 2 game's shader archives are named for its graphics target (Nin_Ounce_NVN2), where the Switch 1 game's name Nin_NX_NVN.
/// </remarks>
public static class GameFolders
{
    private const string Switch2Target = "Nin_Ounce_NVN2";

    public static bool Is(string folder) => (ModelFiles.HasDictionaries(folder) || HasBootup(folder)) && File.Exists(Path.Combine(folder, "System", "RegionLangMask.txt"));

    private static bool HasBootup(string folder) => File.Exists(Path.Combine(folder, "Pack", "Bootup.pack"));

    public static string? Find(string path) => Folders.Above(path).Select(dir => dir.FullName).FirstOrDefault(Is);

    // The dump above the file, else a configured one, preferring the same game.
    public static string? For(ModelDocument document, IEnumerable<string> romfsPaths) => For(document.Path, GameProfiles.Detect(document), romfsPaths);

    // For a model not read yet.
    public static string? For(string path, ReadOnlyMemory<byte> model, IEnumerable<string> romfsPaths) =>
        For(path, GameProfiles.Detect(path, BfresHeaderReader.TryRead(model, out BfresHeader header) ? header.Platform.ToString() : ""), romfsPaths);

    private static string? For(string path, TextureGame? game, IEnumerable<string> romfsPaths) => Find(path) ?? romfsPaths.Where(Is).OrderByDescending(r => IsOf(r, game)).FirstOrDefault();

    // Another game's dictionaries give a file the game can't read.
    public static string? DictionariesFor(TextureGame? game, string documentPath, IEnumerable<string> romfsPaths) =>
        ModelFiles.FindRomfs(documentPath) ?? romfsPaths.FirstOrDefault(r => ModelFiles.HasDictionaries(r) && IsOf(r, game));

    private static bool IsOf(string romfs, TextureGame? game) => game is null || Of(romfs) == game switch
    {
        TextureGame.Totk => ShadedGame.Totk,
        TextureGame.Botw => ShadedGame.Botw,
        _ => ShadedGame.Oot,
    };

    // Game dumps are never written.
    public static bool IsVanilla(string path) => Find(path) is not null;

    // The dump above a path, else the folder set as a romfs that holds it. Null for a path that may be written.
    public static string? Protecting(string path, IEnumerable<string> romfsPaths) => Find(path) ?? romfsPaths.FirstOrDefault(romfs => Holds(romfs, path));

    private static bool Holds(string folder, string path)
    {
        string relative = Path.GetRelativePath(Path.GetFullPath(folder), Path.GetFullPath(path));
        return !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    // The folder above Model, outside a dump. Derived from the path, so mods never mix.
    public static string? ModRoot(string path) =>
        IsVanilla(path) ? null : Folders.Above(path).FirstOrDefault(dir => dir.Parent is not null && dir.Name.Equals("Model", StringComparison.OrdinalIgnoreCase))?.Parent!.FullName;

    public static ShadedGame Of(string folder)
    {
        if (ModelFiles.HasDictionaries(folder))
        {
            string shaders = Path.Combine(folder, "Shader");
            bool switch2 = Directory.Exists(shaders) && Directory.EnumerateFiles(shaders, "*" + Switch2Target + "*").Any();
            return switch2 ? ShadedGame.Oot : ShadedGame.Totk;
        }

        return HasBootup(folder) ? ShadedGame.Botw : ShadedGame.Unknown;
    }
}
