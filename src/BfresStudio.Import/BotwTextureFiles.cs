using BfresSharp;
using BfresSharp.Errors;
using BfresSharp.Model;
using BfShaderSharp.Assets;
using BntxSharp;

namespace BfresStudio.Import;

/// <summary>Writes the textures added to or replaced in a Breath of the Wild model into the model's texture files.</summary>
/// <remarks>
/// The Switch game keeps a model's textures, every mip level with them, in Model/Name.Tex.sbfres: a Yaz0 packed BFRES holding a BNTX. A numbered model, Name-01, also reads those of Name. A texture takes its
/// place in the file that has its name, and a new one joins the model's first file. The file written starts as the mod's own where there is one, else as the game's, so every texture not changed stays as it was.
/// </remarks>
internal static class BotwTextureFiles
{
    // How many files were written, and the folder they went to, or null with none.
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
        IReadOnlyList<string> sources = files.ModelTextureFiles(stem);
        if (sources.Count == 0) throw new InvalidOperationException($"The game has no texture file for {stem}, so its textures were not saved.");

        // What is already in the folder written to is built on, wherever the file was found.
        Dictionary<string, ResFile> read = [];
        ResFile Open(string source)
        {
            string target = Path.Combine(folder, Path.GetFileName(source));
            if (!read.TryGetValue(target, out ResFile? file)) read[target] = file = Read(files, File.Exists(target) ? target : source);
            return file;
        }

        HashSet<string> changed = [];
        foreach (TextureInfo texture in pending)
        {
            string source = sources.FirstOrDefault(s => Textures(Open(s)).Any(b => b.Bntx.Textures.Any(t => t.Name == texture.Name))) ?? sources[0];
            Put(Open(source), texture, Path.GetFileName(source));
            changed.Add(Path.Combine(folder, Path.GetFileName(source)));
        }

        Directory.CreateDirectory(folder);
        foreach (string target in changed) BfresOutput.Write(() => BfresFile.Write(read[target]), target, document, configured);
        return (changed.Count, folder);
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

    // The BNTX files among a file's externals.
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
