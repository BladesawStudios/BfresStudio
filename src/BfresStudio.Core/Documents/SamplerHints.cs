using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BfresStudio;

/// <summary>What a material sampler holds: its plain name and what the shader does with it.</summary>
public sealed record SamplerHint(string Title, string Meaning, string Basis);

/// <summary>The games' sampler names (<c>_a0</c>, <c>_rgh0</c>, <c>_rah1</c>...) explained, from a table built by reading every model of Ocarina of Time and Tears of the Kingdom.</summary>
/// <remarks>A sampler is a stem and a layer number: <c>_rgh0</c> is the stem <c>rgh</c> (roughness) at layer 0. The table is SamplerHints.json, embedded; the survey that makes it is SamplerSurveyTests.</remarks>
public static partial class SamplerHints
{
    private static readonly Lazy<Dictionary<string, SamplerHint>> Table = new(Load);

    public static SamplerHint? Find(string sampler)
    {
        string stem = Stem(sampler);
        if (Table.Value.TryGetValue(stem, out SamplerHint? hint)) return hint;
        if (stem.StartsWith("tera_", StringComparison.Ordinal) || stem.StartsWith("merge_tar", StringComparison.Ordinal)) return new SamplerHint("Terrain sampler", "A system sampler of the terrain shading models; its texture is not part of a model.", "Terrain shading models only.");
        if (stem.StartsWith("grass_", StringComparison.Ordinal)) return new SamplerHint("Grass sampler", "A system sampler of the grass shading models; its texture is not part of a model.", "Grass shading models only.");
        return null;
    }

    /// <summary>The name without its leading underscore and its layer number, lower case.</summary>
    public static string Stem(string sampler)
    {
        string name = sampler.ToLowerInvariant().TrimStart('_');
        string stem = Layer().Replace(name, "");
        return stem.Length == 0 ? name : stem;
    }

    /// <summary>The layer number a sampler ends in, or -1 when it has none.</summary>
    public static int LayerOf(string sampler) => Layer().Match(sampler) is { Success: true } m ? int.Parse(m.Value) : -1;

    [GeneratedRegex(@"\d+$")]
    private static partial Regex Layer();

    private static Dictionary<string, SamplerHint> Load()
    {
        using Stream? stream = typeof(SamplerHints).Assembly.GetManifestResourceStream("BfresStudio.SamplerHints.json");
        if (stream is null) return [];
        using JsonDocument json = JsonDocument.Parse(stream);
        Dictionary<string, SamplerHint> table = [];
        foreach (JsonElement hint in json.RootElement.GetProperty("hints").EnumerateArray())
            table[hint.GetProperty("stem").GetString()!] = new SamplerHint(hint.GetProperty("title").GetString()!, hint.GetProperty("meaning").GetString()!, hint.GetProperty("basis").GetString()!);
        return table;
    }
}
