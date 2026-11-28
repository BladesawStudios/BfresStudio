using System.Collections.Concurrent;
using System.Text.Json;
using BfresSharp;
using BfresSharp.Model;
using ZsDicSharp;

namespace BfresStudio.Import;

/// <summary>Finds every kind of material in a game's Model folder, and keeps the answer so the next start does not have to read the models again.</summary>
/// <remarks>
/// A kind is the shader archive, the shading model, the shader options, the shader's samplers and the vertex attributes. Each material also keeps the names of its own samplers, which say what textures it takes.
/// Reading the models is slow (thousands of compressed files), so it runs on every core and the result is saved as JSON next to the settings, keyed by the romfs folder; a saved catalogue is used as it is.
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
        return Path.Combine(folder, $"materials4-{key}.json");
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

    /// <summary>The model files of a game's Model folder: Switch 2 models are zstd files, Tears of the Kingdom's are in the mesh codec and Breath of the Wild's are Yaz0 .sbfres files. Animation files and the texture files of a Breath of the Wild model carry no materials.</summary>
    public static IEnumerable<string> ModelFilesOf(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly)
            .Where(f =>
            {
                string name = Path.GetFileName(f);
                if (name.Contains(".anim.", StringComparison.OrdinalIgnoreCase) || name.Contains(".Tex", StringComparison.Ordinal) && name.EndsWith(".sbfres", StringComparison.OrdinalIgnoreCase)) return false;
                if (name.EndsWith("_Animation.sbfres", StringComparison.OrdinalIgnoreCase)) return false;
                return name.EndsWith(".bfres.zs", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".bfres.mc", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".sbfres", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".bfres", StringComparison.OrdinalIgnoreCase);
            })
            .Order(StringComparer.Ordinal);

    private sealed class Tally
    {
        public string Archive = "", Model = "";
        public Dictionary<string, string> Options = [];
        public List<string> Attributes = [];
        public int Uses;
        public Dictionary<int, int> SkinCounts = [];
    }

    // Samplers is the material's sampler names joined by spaces, so equal lists are one string to look up.
    private readonly record struct Found(string Kind, string File, string Key, string Name, string Samplers);

    /// <param name="names">The game's table of hashed names, so options and materials read by their names.</param>
    public static MaterialCatalogue Build(string romfs, IReadOnlyDictionary<ulong, string>? names, IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        string folder = Path.Combine(romfs, ModelFolder);
        if (!Directory.Exists(folder)) return MaterialCatalogue.Empty;
        string[] files = [.. ModelFilesOf(folder)];
        // Only a game whose files are zstd (Ocarina of Time, Tears of the Kingdom's packs) has dictionaries; Breath of the Wild's models are Yaz0 or plain.
        ZsDic? dictionaries = ModelFiles.HasDictionaries(romfs) ? ZsDic.FromRomfs(romfs) : null;
        ConcurrentDictionary<string, Tally> tallies = [];
        ConcurrentBag<Found> found = [];
        int done = 0;
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount, CancellationToken = cancel }, path =>
        {
            try
            {
                string relative = Path.GetRelativePath(romfs, path).Replace('\\', '/');
                ResFile file = BfresFile.Read(ModelFiles.ReadModel(romfs, relative, dictionaries));
                foreach (ResModel model in file.Models.Values)
                {
                    // The skin counts of the shapes drawn with each material: they say which shader variants the game has for its kind.
                    List<int>[] skins = [.. Enumerable.Range(0, model.Materials.Count).Select(_ => new List<int>())];
                    foreach (BfresSharp.Model.Geometry.Shape shape in model.Shapes.Values)
                        if (shape.MaterialIndex >= 0 && shape.MaterialIndex < skins.Length) skins[shape.MaterialIndex].Add(shape.VertexSkinCount);
                    for (int i = 0; i < model.Materials.Count; i++) Collect(model.Materials.Keys[i], model.Materials.Values[i], relative, names, tallies, found, skins[i]);
                }
            }
            catch (Exception e) when (e is not OutOfMemoryException and not OperationCanceledException) { Interlocked.Increment(ref Skipped); }
            if (Interlocked.Increment(ref done) % 250 == 0) progress?.Report($"Reading materials: {done:N0} of {files.Length:N0} models");
        });

        List<MaterialKind> kinds = [.. tallies.OrderBy(t => t.Value.Model, StringComparer.Ordinal).ThenBy(t => t.Key, StringComparer.Ordinal).Select(t => new MaterialKind(t.Key, t.Value.Archive, t.Value.Model, t.Value.Options, t.Value.Attributes, t.Value.Uses, t.Value.SkinCounts))];
        Dictionary<string, int> kindIndex = kinds.Select((k, i) => (k.Id, i)).ToDictionary(k => k.Id, k => k.i);
        List<string> fileList = [.. files.Select(f => Path.GetRelativePath(romfs, f).Replace('\\', '/'))];
        Dictionary<string, int> fileIndex = fileList.Select((f, i) => (f, i)).ToDictionary(f => f.f, f => f.i);
        List<string> sets = [.. found.Select(f => f.Samplers).Distinct().Order(StringComparer.Ordinal)];
        Dictionary<string, int> setIndex = sets.Select((s, i) => (s, i)).ToDictionary(s => s.s, s => s.i);
        List<MaterialEntry> entries = [.. found.OrderBy(f => f.File, StringComparer.Ordinal).ThenBy(f => f.Name, StringComparer.Ordinal).ThenBy(f => f.Key, StringComparer.Ordinal).Select(f => new MaterialEntry(kindIndex[f.Kind], fileIndex[f.File], f.Key, f.Name, setIndex[f.Samplers]))];
        return new MaterialCatalogue(kinds, fileList, entries, [.. sets.Select(s => (IReadOnlyList<string>)s.Split(' ', StringSplitOptions.RemoveEmptyEntries))]);
    }

    private static void Collect(string key, BfresSharp.Model.Material.Material material, string file, IReadOnlyDictionary<ulong, string>? names, ConcurrentDictionary<string, Tally> tallies, ConcurrentBag<Found> found, List<int> skins)
    {
        BfresSharp.Model.Material.ShaderAssign assign = material.ShaderAssign;
        if (assign.ShaderArchiveName.Length == 0) return;
        Dictionary<string, string> options = [];
        for (int i = 0; i < assign.ShaderOptions.Count; i++)
            if (assign.ShaderOptions.Values[i] != BfresSharp.Model.Material.ShaderAssign.DefaultValue) options[BfresImporter.Named(assign.ShaderOptions.Keys[i], names)] = assign.ShaderOptions.Values[i];
        List<string> shaderSamplers = [.. assign.SamplerAssigns.Keys.Select(k => BfresImporter.Named(k, names)).Order(StringComparer.Ordinal)];
        string samplers = string.Join(' ', material.Samplers.Keys.Select(k => BfresImporter.Named(k, names)).Order(StringComparer.Ordinal));
        // What the shader reads from a vertex: the attribute it is assigned, or the one it is named after when the assignment is the default.
        List<string> attributes = [.. assign.AttribAssigns.Keys.Select((k, i) => assign.AttribAssigns.Values[i] == BfresSharp.Model.Material.ShaderAssign.DefaultValue ? BfresImporter.Named(k, names) : assign.AttribAssigns.Values[i]).Distinct().Order(StringComparer.Ordinal)];
        string id = $"{assign.ShaderArchiveName}|{assign.ShadingModelName}|{string.Join(",", options.OrderBy(o => o.Key, StringComparer.Ordinal).Select(o => $"{o.Key}={o.Value}"))}|{string.Join(",", shaderSamplers)}|{string.Join(",", attributes)}";
        Tally tally = tallies.GetOrAdd(id, _ => new Tally { Archive = assign.ShaderArchiveName, Model = assign.ShadingModelName, Options = options, Attributes = attributes });
        lock (tally)
        {
            tally.Uses++;
            foreach (int skin in skins) tally.SkinCounts[skin] = tally.SkinCounts.GetValueOrDefault(skin) + 1;
        }
        found.Add(new Found(id, file, key, BfresImporter.Named(material.Name, names), samplers));
    }
}
