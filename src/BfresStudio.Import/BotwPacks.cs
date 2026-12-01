using SarcSharp;

namespace BfresStudio.Import;

/// <summary>A pack the game reads a saved file from, and whether the file went into the mod's copy of it.</summary>
public sealed record PackedSave(string Pack, bool Written);

/// <summary>Writes into a mod's copy of the packs Breath of the Wild keeps some of its model files in.</summary>
/// <remarks>
/// Some models, Link's among them, are only in <c>TitleBG.pack</c> or <c>Bootup_Graphics.pack</c>, and the game never reads a loose copy of one. A mod changes such a file by carrying the whole pack with
/// that entry replaced. The mod's pack is the starting point, else the game's.
/// </remarks>
internal static class BotwPacks
{
    private static readonly string[] Names = ["TitleBG.pack", "Bootup_Graphics.pack"];

    // A saved file that the game reads from a pack goes into the mod's pack too. Null for a file the game reads loose.
    public static PackedSave? Follow(ModelDocument document, string path, byte[] bytes, string? modRoot, IEnumerable<string> romfsPaths)
    {
        if (GameProfiles.Detect(document) != TextureGame.Botw) return null;
        modRoot ??= GameFolders.ModRoot(path);
        string? romfs = GameFolders.For(document, romfsPaths);
        string entry = "Model/" + Path.GetFileName(path);
        foreach (string name in Names)
        {
            string?[] places = [modRoot is null ? null : Path.Combine(modRoot, "Pack", name), romfs is null ? null : Path.Combine(romfs, "Pack", name)];
            if (places.FirstOrDefault(File.Exists) is not { } from || !SarcFile.TryFind(File.ReadAllBytes(from), entry, out _)) continue;
            if (modRoot is null) return new PackedSave(name, false);
            Write(from, Path.Combine(modRoot, "Pack", name), new() { [entry] = bytes });
            return new PackedSave(name, true);
        }

        return null;
    }

    // The pack at from, with these entries in place of its own, written to target.
    public static void Write(string from, string target, Dictionary<string, byte[]> entries)
    {
        SarcFile pack = SarcFile.FromFile(from);
        foreach ((string name, byte[] data) in entries) pack.Set(name, data);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        BfresOutput.Replace(target, pack.Write());
    }
}
