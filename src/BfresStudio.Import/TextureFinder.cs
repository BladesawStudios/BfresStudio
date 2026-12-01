using BfresSharp.Model;
using BntxSharp;

namespace BfresStudio.Import;

// The textures a material copied from a game model names, for the model file at the path. The game model is named relative to the romfs.
public delegate FoundTextures TextureFinder(string path, string copiedFrom, IReadOnlySet<string> wanted);

/// <summary>The textures found for a copied material.</summary>
/// <remarks><see cref="Infos"/> and <see cref="Images"/> are those the edited file reads as it is. <see cref="Brought"/> are those only the model copied from has, each with the BNTX holding it.</remarks>
public sealed record FoundTextures(List<TextureInfo> Infos, List<TextureImage> Images, List<(string Name, byte[] Bntx)> Brought);

/// <summary>Finds a copied material's textures in the game and the edited file's mod.</summary>
/// <remarks>What the edited file would not find on being reopened is looked for as the model copied from finds it, which in BotW is in that model's own texture files.</remarks>
internal static class CopiedTextureSearch
{
    public static TextureFinder In(string romfs, IReadOnlyList<string> folders) => (path, copiedFrom, wanted) =>
    {
        (List<TextureInfo> infos, List<TextureImage> images) = AsOpening(path, wanted, romfs, folders);
        HashSet<string> rest = [.. wanted.Where(w => infos.All(i => i.Name != w))];
        List<(string, byte[])> brought = rest.Count == 0 ? [] :
            [.. AsOpening(Path.Combine(romfs, copiedFrom), rest, romfs, folders).Infos.Where(i => i.Original is { } file && BntxFile.IsBntx(file)).DistinctBy(i => i.Name).Select(i => (i.Name, i.Original!))];
        return new FoundTextures(infos, images, brought);
    };

    private static (List<TextureInfo> Infos, List<TextureImage> Images) AsOpening(string path, IReadOnlySet<string> wanted, string romfs, IReadOnlyList<string> folders)
    {
        try
        {
            using TextureSources sources = new(path, romfs, folders);
            return TextureLoader.Load(new ResFile(), wanted, sources.Find);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return ([], []); }
    }
}
