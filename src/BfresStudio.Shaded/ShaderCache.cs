using BfShaderSharp.Assets;
using BfShaderSharp.Preparation;
using BfShaderSharp.Bfsha;

namespace BfresStudio.Shaded;

/// <summary>Where the files prepared from the user's game dump are kept, and how the shader archive is prepared.</summary>
/// <remarks>
/// Everything here is derived from the user's own romfs on their machine and lives in their application data folder; nothing of the game is shipped. The prepared Model shader archive is
/// made once, which takes about half a minute, and each opened model gets a small asset pack named by the hash of its file, so reopening an unchanged file reuses it.
/// </remarks>
public static class ShaderCache
{
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BfresStudio", "game");

    public static string ModelShaders => Path.Combine(Folder, "Model.bfsp");

    public static string Models => Path.Combine(Folder, "models");

    /// <summary>Prepares the romfs's Model shader archive into <see cref="ModelShaders"/>; the file appears only when it is complete.</summary>
    public static void PrepareShaders(string romfs, IProgress<string>? progress)
    {
        if (!Directory.Exists(romfs)) throw new DirectoryNotFoundException($"The game folder {romfs} does not exist.");
        using RomfsFiles files = new(romfs);
        string path = files.ShaderFiles().FirstOrDefault(p => Path.GetFileName(p).StartsWith("Model.", StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException("The folder has no Shader/Model shader archive; pick the romfs folder of the game.");
        BfshaFile archive = BfshaFile.Read(files.Read(path));
        Directory.CreateDirectory(Folder);
        string temporary = ModelShaders + ".partial";
        using (FileStream output = File.Create(temporary)) ArchivePreparer.Prepare(archive, output, 5, 0, progress);
        File.Move(temporary, ModelShaders, true);
    }

    /// <summary>Prepares one model file into a pack of its own, against the romfs for shader programs and for the textures the file does not carry; returns the pack and the model's name in it.</summary>
    public static (string Pack, string Name) PrepareModel(string romfs, string modelPath, IReadOnlyList<string> dictionarySources)
    {
        byte[] bytes = Import.ModelFiles.ReadBytes(modelPath, dictionarySources);
        string name = RomfsFiles.StemOf(modelPath);
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))[..12];
        Directory.CreateDirectory(Models);
        string pack = Path.Combine(Models, $"{name}-{hash}.bfap");
        if (File.Exists(pack)) return (pack, name);
        string temporary = pack + ".partial";
        AssetResult result;
        using (FileStream output = File.Create(temporary)) result = ModelAssetPreparer.Prepare(new AssetOptions(romfs, []), name, bytes, [], output);
        if (result.Failures.Count > 0) throw new InvalidDataException($"{result.Failures[0].File}: {result.Failures[0].Reason}");
        File.Move(temporary, pack, true);
        return (pack, name);
    }
}
