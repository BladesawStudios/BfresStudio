namespace BfresStudio.Import;

/// <summary>Writes the textures of a saved model into the game's own texture files, where the game looks for them by name.</summary>
/// <remarks>
/// Only the textures added, replaced or stored in another format are written: in the mod folder, which is the one picked for the save or else the one whose Model folder holds the model, and next to the
/// model when there is neither. Tears of the Kingdom (TexToGo, .txtg) and Ocarina of Time (Tex, .bntx.zs) have a file for each texture; <see cref="BotwTextureFiles"/> writes Breath of the Wild's. Nothing is written inside a game dump.
/// </remarks>
public static class GameTextureFiles
{
    // How many files were written, and the folder they went to, or null with none.
    public static (int Written, string? Folder) Write(ModelDocument document, TextureGame? known, string modelPath, string? modRoot, IEnumerable<string> romfsPaths)
    {
        if (known is not { } game) return (0, null);
        if (game == TextureGame.Botw) return BotwTextureFiles.Write(document, modelPath, modRoot, romfsPaths);
        TextureInfo[] pending = [.. document.Textures.Where(t => t.Source is { WriteGameFile: true })];
        if (pending.Length == 0) return (0, null);
        modRoot ??= GameFolders.ModRoot(modelPath);
        string folder = modRoot is null ? Path.GetDirectoryName(Path.GetFullPath(modelPath))! : Path.Combine(modRoot, game == TextureGame.Totk ? "TexToGo" : "Tex");
        if (GameFolders.IsVanilla(Path.Combine(folder, "x"))) throw new InvalidOperationException("Textures are never written inside a game dump.");
        Directory.CreateDirectory(folder);
        string? romfs = GameFolders.DictionariesFor(game, document.Path, romfsPaths);
        using ZsDicSharp.ZsDic? dictionaries = game == TextureGame.Oot && romfs is not null ? ZsDicSharp.ZsDic.FromRomfs(romfs) : null;
        foreach (TextureInfo texture in pending)
        {
            TextureSource source = texture.Source!;
            byte[] bytes = TextureExport.Make(game, texture.Name, source.Plan, source.Rgba, source.Width, source.Height);
            string file = Path.Combine(folder, TextureExport.FileName(game, texture.Name));
            if (dictionaries is not null)
            {
                file += ".zs";
                bytes = dictionaries.Compress(bytes, file);
            }

            File.WriteAllBytes(file, bytes);
        }

        return (pending.Length, folder);
    }
}
