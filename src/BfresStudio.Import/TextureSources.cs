using BfresSharp;
using BfShaderSharp.Assets;
using BntxSharp;

namespace BfresStudio.Import;

/// <summary>Finds the textures a model names but does not carry, where the game would: the model's own texture files, its mod and the game's folders.</summary>
/// <remarks>
/// A Breath of the Wild model keeps its own textures as BNTX files inside its Tex.sbfres, Tex1.sbfres and so on beside it in the Model folder. A mod's textures come before the game's: the mod root the
/// model's file is in is looked in first, so each mod sees its own version of a texture. The game's own are in its Tex folder, and in TexToGo, where Tears of the Kingdom keeps the textures models share.
/// </remarks>
internal sealed class TextureSources : IDisposable
{
    private readonly string _romfs;
    private readonly IReadOnlyList<string> _folders;
    private readonly string? _mod;
    private readonly RomfsFiles _files;
    private readonly Lazy<UnifyTex> _unify;
    private readonly Lazy<Dictionary<string, byte[]>> _own;
    private readonly Lazy<IReadOnlyDictionary<ulong, string>?> _names;

    public TextureSources(string model, string romfs, IReadOnlyList<string> folders)
    {
        (_romfs, _folders, _mod) = (romfs, folders, GameFolders.ModRoot(model));
        _files = new RomfsFiles(romfs);
        _unify = new Lazy<UnifyTex>(() => UnifyTex.Load(_files));
        _own = new Lazy<Dictionary<string, byte[]>>(() => OwnTextures(romfs, RomfsFiles.StemOf(model)));
        _names = new Lazy<IReadOnlyDictionary<ulong, string>?>(() => _files.ExternalNames());
    }

    // The names behind the hashes the game's files use, or null for a game that has none.
    public IReadOnlyDictionary<ulong, string>? Names => _names.Value;

    // The bytes of the file that holds a texture, or null when no file does.
    public byte[]? Find(string name)
    {
        if (_own.Value.TryGetValue(name, out byte[]? embedded)) return embedded;
        if (_mod is not null && ModTextureFile(_mod, name) is { } modded) return ModelFiles.ReadBytes(modded, [_romfs, .. _folders]);
        string? file = GameTextureFile(name) ?? (_unify.Value.TargetOf(name) is { } target ? GameTextureFile(target) : null);
        return file is null ? null : _files.Read(file);
    }

    public void Dispose() => _files.Dispose();

    // A texture's file in the game's folders: Tex for BNTX files, and TexToGo for TXTG or BNTX files.
    private string? GameTextureFile(string name) =>
        _files.TextureFile(name) ?? new[] { ".txtg", ".bntx.zs", ".bntx" }.Select(extension => Path.Combine(_romfs, "TexToGo", name + extension)).FirstOrDefault(File.Exists);

    // A texture file of a mod: TexToGo for TXTG or BNTX, Tex for BNTX, by the texture's name.
    private static string? ModTextureFile(string mod, string name) =>
        new[] { ("TexToGo", ".txtg"), ("TexToGo", ".bntx.zs"), ("TexToGo", ".bntx"), ("Tex", ".bntx.zs"), ("Tex", ".bntx") }.Select(f => Path.Combine(mod, f.Item1, name + f.Item2)).FirstOrDefault(File.Exists);

    // The BNTX files of a model's Tex files by the name of each texture in them, each file once under every name it holds.
    private static Dictionary<string, byte[]> OwnTextures(string romfs, string stem)
    {
        Dictionary<string, byte[]> byName = new(StringComparer.Ordinal);
        foreach (string texFile in Directory.Exists(Path.Combine(romfs, "Model")) ? Directory.EnumerateFiles(Path.Combine(romfs, "Model"), stem + ".Tex*.sbfres").Order(StringComparer.Ordinal) : Enumerable.Empty<string>())
        {
            try
            {
                foreach (var external in BfresFile.Read(ModelFiles.ReadModel(romfs, Path.GetRelativePath(romfs, texFile), null)).ExternalFiles.Where(e => BntxFile.IsBntx(e.Value.Data.Span)))
                {
                    byte[] data = external.Value.Data.ToArray();
                    foreach (BntxTexture texture in BntxFile.Load(data).Textures) byName.TryAdd(texture.Name, data);
                }
            }
            catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or NotSupportedException or IndexOutOfRangeException) { }
        }

        return byName;
    }
}
