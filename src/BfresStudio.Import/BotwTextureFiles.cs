using BfresSharp;
using BfresSharp.Errors;
using BfresSharp.Model;
using BfShaderSharp.Assets;
using BntxSharp;
using SarcSharp;

namespace BfresStudio.Import;

/// <summary>Writes the textures added to or replaced in a Breath of the Wild model into the model's texture files.</summary>
/// <remarks>
/// BotW keeps textures and their mips in <c>Model/Name.Tex.sbfres</c> (Yaz0 BFRES with a BNTX), and <c>Name-01</c> also reads <c>Name</c>'s. New textures join the first file. Files inside
/// <c>TitleBG.pack</c> or <c>Bootup_Graphics.pack</c> are written into the mod's copy of the pack. The mod's file is the starting point, else the game's.
/// </remarks>
internal static class BotwTextureFiles
{
    public static (int Written, string? Folder) Write(ModelDocument document, string modelPath, string? modRoot, IEnumerable<string> romfsPaths)
    {
        TextureInfo[] pending = [.. document.Textures.Where(t => t.Held is not null)];
        if (pending.Length == 0) return (0, null);
        modRoot ??= GameFolders.ModRoot(modelPath);
        string folder = modRoot is null ? Path.GetDirectoryName(Path.GetFullPath(modelPath))! : Path.Combine(modRoot, "Model");
        string[] configured = [.. romfsPaths];
        string romfs = GameFolders.For(document, configured) ?? throw new InvalidOperationException("Saving a texture needs the game's romfs folder, which has the model's texture file. Add it in Preferences > Game.");
        using RomfsFiles files = new(romfs, modRoot is null ? [] : [modRoot]);
        string stem = RomfsFiles.StemOf(modelPath);
        // A file the game keeps in a pack is read from there, even with a loose file of the same name about.
        string[] sources = [.. files.ModelTextureFiles(stem).GroupBy(Path.GetFileName).Select(same => same.FirstOrDefault(PackedFiles.IsNested) ?? same.First())];
        if (sources.Length == 0) throw new InvalidOperationException($"The game has no texture file for {stem}, so its textures were not saved.");

        // What is already in the folder written to is built on, wherever the file was found. A packed file is found in the mod's pack first.
        Dictionary<string, ResFile> read = [];
        ResFile Open(string source)
        {
            string target = Path.Combine(folder, Path.GetFileName(source));
            if (!read.TryGetValue(source, out ResFile? file)) read[source] = file = Read(files, !InPack(source, modRoot) && File.Exists(target) ? target : source);
            return file;
        }

        HashSet<string> changed = [];
        foreach (TextureInfo texture in pending)
        {
            string source = sources.FirstOrDefault(s => Textures(Open(s)).Any(b => b.Bntx.Textures.Any(t => t.Name == texture.Name))) ?? sources[0];
            Put(Open(source), texture, Path.GetFileName(source));
            changed.Add(source);
        }

        List<string> folders = [];
        foreach (string source in changed.Where(s => !InPack(s, modRoot)))
        {
            Directory.CreateDirectory(folder);
            BfresOutput.Write(() => BfresFile.Write(read[source]), Path.Combine(folder, Path.GetFileName(source)), document, configured);
            folders.Add(folder);
        }

        foreach (var pack in changed.Where(s => InPack(s, modRoot)).GroupBy(s => PackedFiles.Split(s).Pack))
        {
            string target = Path.Combine(modRoot!, "Pack", Path.GetFileName(pack.Key));
            WritePack(files.Resolve(pack.Key)!, target, pack.ToDictionary(s => PackedFiles.Split(s).Entry, s => BfresOutput.Packed(() => BfresFile.Write(read[s]), s, document, configured)));
            folders.Add(Path.GetDirectoryName(target)!);
        }

        // With both loose and packed files written, the mod folder is reported.
        return (changed.Count, folders.Distinct().Count() == 1 ? folders[0] : modRoot);
    }

    // With no mod folder to hold a copy of the pack, a packed file is written loose like any other.
    private static bool InPack(string source, string? modRoot) => modRoot is not null && PackedFiles.IsNested(source);

    // The pack at from, with these entries in place of its own, written to target.
    private static void WritePack(string from, string target, Dictionary<string, byte[]> entries)
    {
        SarcFile pack = SarcFile.FromFile(from);
        foreach ((string name, byte[] data) in entries) pack.Set(name, data);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        BfresOutput.Replace(target, pack.Write());
    }

    // A texture made from a picture is stored into the one it replaces, which keeps what else that one carries; one copied from another file takes its place whole.
    private static void Put(ResFile file, TextureInfo texture, string name)
    {
        List<(ExternalFile External, BntxFile Bntx)> all = [.. Textures(file)];
        if (all.Count == 0) throw new InvalidDataException($"{name} holds no textures to add to.");
        (ExternalFile external, BntxFile bntx) = all.FirstOrDefault(b => b.Bntx.Textures.Any(t => t.Name == texture.Name)) is { Bntx: not null } holder ? holder : all[0];
        int at = bntx.Textures.FindIndex(t => t.Name == texture.Name);
        if (at >= 0 && texture.Source is { } source) TextureBaker.BakeInto(bntx.Textures[at], source.Plan, source.Rgba, source.Width, source.Height);
        else
        {
            BntxTexture held = BntxFile.Load(texture.Held!).Textures.First(t => t.Name == texture.Name);
            if (at >= 0) bntx.Textures[at] = held;
            else bntx.Textures.Add(held);
        }

        external.Data = bntx.Save();
    }

    private static IEnumerable<(ExternalFile External, BntxFile Bntx)> Textures(ResFile file) =>
        file.ExternalFiles.Values.Where(e => BntxFile.IsBntx(e.Data.Span)).Select(e => (e, BntxFile.Load(e.Data.Span)));

    private static ResFile Read(RomfsFiles files, string path)
    {
        try { return BfresFile.Read(files.Read(path)); }
        catch (Exception e) when (e is BfresFormatException or ArgumentException or IndexOutOfRangeException)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} could not be read: {e.Message}", e);
        }
    }
}
