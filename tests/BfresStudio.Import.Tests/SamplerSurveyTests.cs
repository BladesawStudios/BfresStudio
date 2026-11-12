using System.Collections.Concurrent;
using System.Text.Json;
using BfresSharp;
using BfresSharp.Model;
using ZsDicSharp;

namespace BfresStudio.Import.Tests;

// Not a test: with SURVEY_ROMFS and SURVEY_OUT set it reads every model of a game and writes how each sampler name is used (what the textures put in it are called), to build the sampler hints.
public sealed class SamplerSurveyTests
{
    [Fact]
    public void Survey()
    {
        string? romfs = Environment.GetEnvironmentVariable("SURVEY_ROMFS"), output = Environment.GetEnvironmentVariable("SURVEY_OUT");
        if (romfs is null || output is null) return;
        using BfShaderSharp.Assets.RomfsFiles files = new(romfs);
        IReadOnlyDictionary<ulong, string>? names = files.ExternalNames();
        ZsDic dictionaries = ZsDic.FromRomfs(romfs);
        ConcurrentDictionary<string, ConcurrentDictionary<string, int>> suffixes = [], models = [], options = [];
        ConcurrentDictionary<string, int> counts = [];
        ConcurrentDictionary<string, ConcurrentDictionary<string, int>> selects = [];
        string[] paths = [.. Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.*").Where(f => (f.EndsWith(".zs") || f.EndsWith(".mc")) && !f.Contains(".anim."))];
        Parallel.ForEach(paths, path =>
        {
            try
            {
                ResFile file = BfresFile.Read(ModelFiles.ReadModel(romfs, Path.GetRelativePath(romfs, path).Replace('\\', '/'), dictionaries));
                foreach (ResModel model in file.Models.Values)
                    foreach (var material in model.Materials.Values)
                    {
                        var assign = material.ShaderAssign;
                        string shading = assign.ShadingModelName;
                        HashSet<string> present = [.. Enumerable.Range(0, material.Samplers.Count).Select(i => BfresImporter.Named(material.Samplers.Keys[i], names))];
                        for (int i = 0; i < assign.ShaderOptions.Count; i++)
                        {
                            string option = BfresImporter.Named(assign.ShaderOptions.Keys[i], names);
                            if (!option.EndsWith("_select")) continue;
                            string key = option + "=" + assign.ShaderOptions.Values[i];
                            ConcurrentDictionary<string, int> bucket = selects.GetOrAdd(key, _ => []);
                            bucket.AddOrUpdate("#total", 1, (_, n) => n + 1);
                            foreach (string sampler in present) bucket.AddOrUpdate(sampler, 1, (_, n) => n + 1);
                        }

                        for (int i = 0; i < material.Samplers.Count && i < material.TextureRefs.Count; i++)
                        {
                            string sampler = BfresImporter.Named(material.Samplers.Keys[i], names), texture = material.TextureRefs[i];
                            counts.AddOrUpdate(sampler, 1, (_, n) => n + 1);
                            int cut = texture.LastIndexOf('_');
                            string suffix = (cut >= 0 ? texture[(cut + 1)..] : texture).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                            suffixes.GetOrAdd(sampler, _ => []).AddOrUpdate(suffix, 1, (_, n) => n + 1);
                            models.GetOrAdd(sampler, _ => []).AddOrUpdate(shading, 1, (_, n) => n + 1);
                        }

                        for (int i = 0; i < assign.ShaderOptions.Count; i++)
                        {
                            string name = BfresImporter.Named(assign.ShaderOptions.Keys[i], names);
                            if (name.Contains("select") || name.Contains("sampler") || name.Contains("mapping") || name.Contains("texture"))
                                options.GetOrAdd(name, _ => []).AddOrUpdate(assign.ShaderOptions.Values[i], 1, (_, n) => n + 1);
                        }
                    }
            }
            catch (Exception e) when (e is not OutOfMemoryException) { }
        });

        static object Top(ConcurrentDictionary<string, int> d, int n) => d.OrderByDescending(p => p.Value).Take(n).ToDictionary(p => p.Key, p => p.Value);
        var result = new
        {
            Samplers = counts.OrderByDescending(p => p.Value).ToDictionary(p => p.Key, p => new { Uses = p.Value, TextureSuffixes = Top(suffixes[p.Key], 12), ShadingModels = Top(models[p.Key], 6) }),
            Selects = selects.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => p.Value.OrderByDescending(q => q.Value).Take(8).ToDictionary(q => q.Key, q => q.Value)),
            Options = options.OrderBy(p => p.Key).ToDictionary(p => p.Key, p => Top(p.Value, 10)),
        };
        File.WriteAllText(output, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
}
