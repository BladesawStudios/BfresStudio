namespace BfresStudio.Import;

/// <summary>Writes the textures of a saved model into the game's own texture files, where the game looks for them by name.</summary>
/// <remarks>
/// Only added, replaced or reformatted textures are written, into the mod folder (picked, else the model's) or beside the model. TotK uses TexToGo <c>.txtg</c>, OoT Tex <c>.bntx.zs</c>, BotW
/// <see cref="BotwTextureFiles"/>. Game dumps are never written.
/// </remarks>
public static class GameTextureFiles
{
    public static (int Written, string? Folder) Write(ModelDocument document, TextureGame? known, string modelPath, string? modRoot, IEnumerable<string> romfsPaths)
    {
        if (known is not { } game) return (0, null);
        if (game == TextureGame.Botw) return BotwTextureFiles.Write(document, modelPath, modRoot, romfsPaths);
        TextureInfo[] pending = [.. document.Textures.Where(t => t.Source is { WriteGameFile: true } || (t.Source is null && t.Held is not null))];
        if (pending.Length == 0) return (0, null);
        modRoot ??= GameFolders.ModRoot(modelPath);
        string folder = modRoot is null ? Path.GetDirectoryName(Path.GetFullPath(modelPath))! : Path.Combine(modRoot, game == TextureGame.Totk ? "TexToGo" : "Tex");
        if (GameFolders.IsVanilla(Path.Combine(folder, "x"))) throw new InvalidOperationException("Textures are never written inside a game dump.");
        Directory.CreateDirectory(folder);
        string? romfs = GameFolders.DictionariesFor(game, document.Path, romfsPaths);
        using ZsDicSharp.ZsDic? dictionaries = game == TextureGame.Oot && romfs is not null ? ZsDicSharp.ZsDic.FromRomfs(romfs) : null;
        foreach (TextureInfo texture in pending)
        {
            byte[] bytes = texture.Source is { } source ? TextureExport.Make(game, texture.Name, source.Plan, source.Rgba, source.Width, source.Height) : texture.Held!;
            string file = Path.Combine(folder, TextureExport.FileName(game, texture.Name, bytes));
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
