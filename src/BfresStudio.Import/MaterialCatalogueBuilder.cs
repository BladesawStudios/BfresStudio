using System.Collections.Concurrent;
using System.Text.Json;
using BfresSharp;
using BfresSharp.Model;
using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>Finds every kind of material in a game's Model folder, and keeps the answer so the next start does not have to read the models again.</summary>
/// <remarks>
/// A kind is the shader archive, the shading model, the shader options and the samplers that are fed. Reading the models is slow (thousands of compressed files), so it runs on every core and the result is
/// saved as JSON next to the settings, keyed by the romfs folder; a saved catalogue is used as it is.
/// </remarks>
public static class MaterialCatalogueBuilder
{
    /// <summary>The folder the game keeps its model files in, relative to the romfs.</summary>
    public const string ModelFolder = "Model";

    /// <summary>How many model files the last build could not read (a file the codec or the BFRES reader refused).</summary>
    public static int Skipped;

    public static string CachePath(string romfs)
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BfresStudio");
        string key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(romfs).ToLowerInvariant())))[..12];
        return Path.Combine(folder, $"materials-{key}.json");
    }

    /// <summary>The saved catalogue of this romfs, or null when there is none (or it cannot be read).</summary>
    public static MaterialCatalogue? LoadSaved(string romfs)
    {
        try
        {
            string path = CachePath(romfs);
            return File.Exists(path) ? JsonSerializer.Deserialize<MaterialCatalogue>(File.ReadAllText(path)) : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    public static void Save(string romfs, MaterialCatalogue catalogue)
    {
        try
        {
            string path = CachePath(romfs);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(catalogue));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private sealed class Tally
    {
        public string Archive = "", Model = "";
        public Dictionary<string, string> Options = [];
        public List<string> Samplers = [];
        public int Uses;
        public (string File, string Key, string Name)? Example;
    }

    /// <param name="names">The game's table of hashed names, so options and materials read by their names.</param>
    public static MaterialCatalogue Build(string romfs, IReadOnlyDictionary<ulong, string>? names, IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        string folder = Path.Combine(romfs, ModelFolder);
        if (!Directory.Exists(folder)) return MaterialCatalogue.Empty;
        // Switch 2 models are zstd files and Tears of the Kingdom's are in the mesh codec; animation files carry no materials.
        string[] files = [.. Directory.GetFiles(folder, "*.bfres.*").Where(f => (f.EndsWith(".zs", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".mc", StringComparison.OrdinalIgnoreCase)) && !f.Contains(".anim.", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal)];
        ZsDic dictionaries = ZsDic.FromRomfs(romfs);
        ConcurrentDictionary<string, Tally> tallies = [];
        int done = 0;
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount, CancellationToken = cancel }, path =>
        {
            try
            {
                string relative = Path.GetRelativePath(romfs, path).Replace('\\', '/');
                ResFile file = BfresFile.Read(ModelFiles.ReadModel(romfs, relative, dictionaries));
                foreach (ResModel model in file.Models.Values)
                    for (int i = 0; i < model.Materials.Count; i++) Collect(model.Materials.Keys[i], model.Materials.Values[i], relative, names, tallies);
            }
            catch (Exception e) when (e is not OutOfMemoryException and not OperationCanceledException) { Interlocked.Increment(ref Skipped); }
            if (Interlocked.Increment(ref done) % 250 == 0) progress?.Report($"Reading materials: {done:N0} of {files.Length:N0} models");
        });

        return new MaterialCatalogue([.. tallies.OrderBy(t => t.Value.Model, StringComparer.Ordinal).ThenBy(t => t.Key, StringComparer.Ordinal).Select(t => ToKind(t.Key, t.Value))]);
    }

    private static void Collect(string key, BfresSharp.Model.Material.Material material, string file, IReadOnlyDictionary<ulong, string>? names, ConcurrentDictionary<string, Tally> tallies)
    {
        BfresSharp.Model.Material.ShaderAssign assign = material.ShaderAssign;
        if (assign.ShaderArchiveName.Length == 0) return;
        Dictionary<string, string> options = [];
        for (int i = 0; i < assign.ShaderOptions.Count; i++)
            if (assign.ShaderOptions.Values[i] != BfresSharp.Model.Material.ShaderAssign.DefaultValue) options[BfresImporter.Named(assign.ShaderOptions.Keys[i], names)] = assign.ShaderOptions.Values[i];
        List<string> samplers = [.. assign.SamplerAssigns.Keys.Select(k => BfresImporter.Named(k, names)).Order(StringComparer.Ordinal)];
        string id = $"{assign.ShaderArchiveName}|{assign.ShadingModelName}|{string.Join(",", options.OrderBy(o => o.Key, StringComparer.Ordinal).Select(o => $"{o.Key}={o.Value}"))}|{string.Join(",", samplers)}";
        Tally tally = tallies.GetOrAdd(id, _ => new Tally { Archive = assign.ShaderArchiveName, Model = assign.ShadingModelName, Options = options, Samplers = samplers });
        lock (tally)
        {
            tally.Uses++;
            string name = BfresImporter.Named(material.Name, names);
            if (tally.Example is not { } example || string.CompareOrdinal(file + name, example.File + example.Name) < 0) tally.Example = (file, key, name);
        }
    }

    private static MaterialKind ToKind(string id, Tally t) => new(id, t.Archive, t.Model, t.Options, t.Samplers, t.Uses, t.Example!.Value.File, t.Example.Value.Key, t.Example.Value.Name);
}
