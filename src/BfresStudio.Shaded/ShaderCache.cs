using BfShaderSharp.Assets;
using BfShaderSharp.Bfsha;
using BfShaderSharp.Pack.Records;
using BfShaderSharp.Preparation;
using OwlRenderingSharp;
using OwlRenderingSharp.Content;
using OwlRenderingSharp.Graph;

namespace BfresStudio.Shaded;

/// <summary>What was prepared for one model: its asset pack, its prepared shader archive and its name inside the pack.</summary>
public sealed record PreparedModel(string Pack, string Shaders, string Name);

/// <summary>Where the files prepared from the user's game dump are kept, and how a model is prepared into them.</summary>
/// <remarks>
/// Everything here is derived from the user's own romfs on their machine and lives in their application data folder; nothing of the game is shipped. A model is prepared on its own: its
/// materials pick their shader programs, and only those programs are decompiled into a prepared shader archive for it, which takes seconds where the whole game's archive takes minutes. Both
/// files are named by the hash of the model file, so reopening an unchanged file reuses them.
/// </remarks>
public static class ShaderCache
{
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BfresStudio", "game");

    public static string Models => Path.Combine(Folder, "models");

    /// <summary>Prepares one model file against the romfs, which supplies shader programs and the textures the file does not carry. <paramref name="stage"/> is told what is being done.</summary>
    public static PreparedModel PrepareModel(string romfs, string modelPath, IReadOnlyList<string> romfsPaths, IProgress<string>? stage = null, byte[]? edited = null)
    {
        stage?.Report("Reading the model");
        // An edited model is prepared from its bytes as they are now (plain BFRES), not from the file on disk.
        byte[] bytes = edited ?? Import.ModelFiles.ReadBytes(modelPath, romfsPaths);
        string name = RomfsFiles.StemOf(modelPath);
        string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))[..12];
        Directory.CreateDirectory(Models);
        string stem = Path.Combine(Models, $"{name}-{hash}");
        string pack = stem + ".bfap", shaders = stem + ".bfsp";
        if (File.Exists(pack) && File.Exists(shaders)) return new PreparedModel(pack, shaders, name);

        stage?.Report("Preparing the model's materials and textures");
        ProgramUse? use = null;
        AssetResult result;
        using (FileStream output = File.Create(pack + ".partial"))
            result = ModelAssetPreparer.Prepare(new AssetOptions(romfs, [], Storage: TextureStorage.Linear), name, bytes, [], output, programs => use = programs);
        if (result.Failures.Count > 0) throw new InvalidDataException($"{result.Failures[0].File}: {result.Failures[0].Reason}");
        PrepareShaders(romfs, pack + ".partial", name, use ?? new ProgramUse(), shaders, stage);
        File.Move(pack + ".partial", pack, true);
        return new PreparedModel(pack, shaders, name);
    }

    // The Model shader archive, cut down to the programs the renderer will pick for this model. The materials name one program each, but the renderer also draws every material in other passes
    // (depth, shadow, cubemap) and for the skin weight counts of its shapes, and picks a program for each from the shading model's options. So the archive is prepared once for the materials'
    // own programs, which is quick, and that archive's options are then used to work out the full set the renderer will ask for; it is prepared again for that set.
    private static void PrepareShaders(string romfs, string pack, string modelName, ProgramUse use, string output, IProgress<string>? stage)
    {
        using RomfsFiles files = new(romfs);
        string path = files.ShaderFiles().FirstOrDefault(p => Path.GetFileName(p).StartsWith("Model.", StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException("The folder has no Shader/Model shader archive; pick the romfs folder of the game.");
        stage?.Report("Preparing the shaders this model uses");
        BfshaFile archive = BfshaFile.Read(files.Read(path));
        Write(archive, output, use.Of(archive.Name));
        stage?.Report("Working out the shaders for every pass");
        ProgramUse all = Passes(pack, output, modelName, archive.Name, use);
        stage?.Report("Preparing the shaders for every pass");
        Write(archive, output, all.Of(archive.Name));
    }

    private static void Write(BfshaFile archive, string output, IReadOnlyDictionary<string, IReadOnlySet<int>> wanted)
    {
        using (FileStream stream = File.Create(output + ".partial")) ArchivePreparer.Prepare(archive, stream, 5, 0, null, wanted);
        File.Move(output + ".partial", output, true);
    }

    private static ProgramUse Passes(string pack, string shaders, string modelName, string archiveName, ProgramUse use)
    {
        ProgramUse all = new();
        foreach ((string model, IReadOnlySet<int> programs) in use.Of(archiveName))
            foreach (int program in programs) all.Add(archiveName, model, program);
        using ContentSet content = new(new CollectingDiagnostics());
        content.AddPack(pack);
        content.AddShaders(archiveName, shaders);
        ModelRecord record = content.FindModel(modelName) ?? throw new InvalidDataException($"The prepared pack has no model {modelName}.");
        PassProgramSelector selector = new(content, PassOptions.Standalone);
        for (int m = 0; m < record.Materials.Count; m++)
        {
            MaterialRecord material = content.Material(record.Materials[m].Material);
            HashSet<int> skins = [0];
            foreach (ShapeRef shape in record.Shapes.Where(s => s.MaterialIndex == m)) skins.Add(content.Shape(shape.Shape).SkinCount);
            foreach (RenderPass pass in Enum.GetValues<RenderPass>())
                foreach (int skin in skins) all.Add(material.ShaderArchive, material.ShadingModel, selector.Select(material, pass, skin));
        }

        return all;
    }
}
