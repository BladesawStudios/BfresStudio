using BfShaderSharp.Assets;
using BfShaderSharp.Bfsha;
using BfShaderSharp.Lookup;

namespace BfresStudio.Import;

/// <summary>Says what a material's shader can be changed to, from the shader archives of the game the opened file belongs to.</summary>
/// <remarks>What is read of a shading model, its static options and the keys of its programs, is kept for the next question; the archive it came from is not. Safe to ask from any thread.</remarks>
public sealed class GameShaders(Func<IReadOnlyList<string>> romfsPaths) : IShaderSource
{
    private readonly Lock _gate = new();
    private readonly Dictionary<(string Romfs, string Archive, string Model), ProgramVariants?> _read = [];

    public MaterialShaders Of(ModelDocument document, MaterialData material)
    {
        if (GameFolders.For(document, romfsPaths()) is not { } romfs) return MaterialShaders.Locked("Add the game's romfs folder in Preferences to change shader settings.");
        try
        {
            return Variants(romfs, material.ShaderArchive, material.ShadingModel) is { } variants
                ? ShaderChoiceFinder.Of(variants, material, GameProfiles.Detect(document) != TextureGame.Botw)
                : MaterialShaders.Locked($"The game has no shading model {material.ShadingModel} in an archive {material.ShaderArchive}.");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return MaterialShaders.Locked($"The game's shaders could not be read: {e.Message}");
        }
    }

    private ProgramVariants? Variants(string romfs, string archive, string model)
    {
        lock (_gate)
        {
            if (!_read.TryGetValue((romfs, archive, model), out ProgramVariants? variants)) _read[(romfs, archive, model)] = variants = Read(romfs, archive, model);
            return variants;
        }
    }

    // An archive's file is named for it: material.Product...bfsha holds the archive material.
    private static ProgramVariants? Read(string romfs, string archive, string model)
    {
        using RomfsFiles files = new(romfs);
        foreach (string path in files.ShaderFiles().Where(p => Path.GetFileName(p).StartsWith(archive + ".", StringComparison.Ordinal)))
        {
            BfshaFile read = BfshaFile.Read(files.Read(path));
            if (read.Name == archive && read.Model(model) is { } found) return ProgramVariants.Of(found);
        }

        return null;
    }
}
