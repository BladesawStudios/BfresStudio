using BfresSharp;
using BfShaderSharp.Assets;
using BntxSharp;

namespace BfresStudio.Import;

/// <summary>Finds the textures a model names but does not carry, where the game would: the model's own texture files, its mod and the game's folders.</summary>
/// <remarks>BotW reads its model's Tex files (numbered models also the base name's, numbered faces the shared ones). A mod wins over the game, whose textures are in Tex and, in TotK, TexToGo.</remarks>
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
        _files = new RomfsFiles(romfs, _mod is null ? [] : [_mod]);
        _unify = new Lazy<UnifyTex>(() => UnifyTex.Load(_files));
        _own = new Lazy<Dictionary<string, byte[]>>(() => OwnTextures(_files, RomfsFiles.StemOf(model)));
        _names = new Lazy<IReadOnlyDictionary<ulong, string>?>(() => _files.ExternalNames());
    }

    // Null for games without hashed names.
    public IReadOnlyDictionary<ulong, string>? Names => _names.Value;

    public byte[]? Find(string name)
    {
        if (_own.Value.TryGetValue(name, out byte[]? embedded)) return embedded;
        if (_mod is not null && ModTextureFile(_mod, name) is { } modded) return ModelFiles.ReadBytes(modded, [_romfs, .. _folders]);
        string? file = GameTextureFile(name) ?? (_unify.Value.TargetOf(name) is { } target ? GameTextureFile(target) : null);
        return file is null ? null : _files.Read(file);
    }

    public void Dispose() => _files.Dispose();

    private string? GameTextureFile(string name) =>
        _files.TextureFile(name) ?? new[] { ".txtg", ".bntx.zs", ".bntx" }.Select(extension => Path.Combine(_romfs, "TexToGo", name + extension)).FirstOrDefault(File.Exists);

    private static string? ModTextureFile(string mod, string name) =>
        new[] { ("TexToGo", ".txtg"), ("TexToGo", ".bntx.zs"), ("TexToGo", ".bntx"), ("Tex", ".bntx.zs"), ("Tex", ".bntx") }.Select(f => Path.Combine(mod, f.Item1, name + f.Item2)).FirstOrDefault(File.Exists);

    private static Dictionary<string, byte[]> OwnTextures(RomfsFiles files, string stem)
    {
        Dictionary<string, byte[]> byName = new(StringComparer.Ordinal);
        foreach (string texFile in files.ModelTextureFiles(stem))
        {
            try
            {
                foreach (var external in BfresFile.Read(files.Read(texFile)).ExternalFiles.Where(e => BntxFile.IsBntx(e.Value.Data.Span)))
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
