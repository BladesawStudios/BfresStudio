using BfresSharp.Container;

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

    // The game dump a document's file belongs to: the one above it, else the first configured one of its game, and failing that the first configured one.
    public static string? For(ModelDocument document, IEnumerable<string> romfsPaths) => For(document.Path, GameProfiles.Detect(document), romfsPaths);

    // The same for a model that is not read yet, whose game its name and BFRES header tell.
    public static string? For(string path, ReadOnlyMemory<byte> model, IEnumerable<string> romfsPaths) =>
        For(path, GameProfiles.Detect(path, BfresHeaderReader.TryRead(model, out BfresHeader header) ? header.Platform.ToString() : ""), romfsPaths);

    private static string? For(string path, TextureGame? game, IEnumerable<string> romfsPaths) => Find(path) ?? romfsPaths.Where(Is).OrderByDescending(r => IsOf(r, game)).FirstOrDefault();

    // The romfs whose dictionaries compress a file saved for a document: the dump the document is in, else the first configured one of its game. Dictionaries of another game give a file the game cannot read.
    public static string? DictionariesFor(TextureGame? game, string documentPath, IEnumerable<string> romfsPaths) =>
        ModelFiles.FindRomfs(documentPath) ?? romfsPaths.FirstOrDefault(r => ModelFiles.HasDictionaries(r) && IsOf(r, game));

    // True of every folder when the game is not known.
    private static bool IsOf(string romfs, TextureGame? game) => game is null || Of(romfs) == game switch
    {
        TextureGame.Totk => ShadedGame.Totk,
        TextureGame.Botw => ShadedGame.Botw,
        _ => ShadedGame.Oot,
    };

    /// <summary>True when the path is inside a game dump (a romfs with the game's ZsDic pack, or Bootup.pack for Breath of the Wild). Those files are the game's own and are never written; a mod is saved into a folder of its own.</summary>
    public static bool IsVanilla(string path) => Find(path) is not null;

    /// <summary>The root of the mod a model file belongs to: the folder above the <c>Model</c> folder it sits in, when that is not a game dump. Nothing is stored for it; it comes from where the file is, so several mods that edit the same texture never mix.</summary>
    public static string? ModRoot(string path)
    {
        if (IsVanilla(path)) return null;
        for (DirectoryInfo? dir = new(Path.GetDirectoryName(Path.GetFullPath(path))!); dir?.Parent is not null; dir = dir.Parent)
            if (dir.Name.Equals("Model", StringComparison.OrdinalIgnoreCase)) return dir.Parent.FullName;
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
