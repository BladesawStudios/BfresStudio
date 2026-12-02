namespace BfresStudio;

/// <summary>One material that matched a search: its position in the catalogue's entries, how well it matched, and whether the model's vertex data can feed it.</summary>
public readonly record struct MaterialMatch(int Entry, int Score, bool Compatible);

/// <summary>Finds materials of the game's catalogue by what is typed (the material's name, the model it comes from, and its shader, options and samplers) and by the textures it is wanted to take.</summary>
/// <remarks>
/// Every word typed must match. Whole name parts score best (split at underscores, dots and case changes), then part starts, then insides; <c>@</c> searches model names only, <c>#</c> shader
/// descriptions and samplers. Results are ordered compatible first, then by score and name. Compatible means each target object can take a skin count the game uses the kind with
/// (<see cref="SkinFit"/>) and has, or can be given, the vertex attributes it reads (<see cref="VertexAttributes"/>); with no targets, everything is.
/// </remarks>
public sealed class MaterialSearch
{
    private readonly MaterialCatalogue _catalogue;
    private readonly string[][] _nameParts, _modelParts;
    private readonly string[] _name, _model, _kind, _samplers;

    public MaterialSearch(MaterialCatalogue catalogue)
    {
        _catalogue = catalogue;
        int count = catalogue.Entries.Count;
        _name = new string[count];
        _model = new string[count];
        _nameParts = new string[count][];
        _modelParts = new string[count][];
        _kind = [.. catalogue.Kinds.Select(k => $"{k.ShadingModel} {k.Archive} {string.Join(' ', k.Options.Select(o => o.Key + "=" + o.Value))}".ToLowerInvariant())];
        _samplers = [.. catalogue.SamplerSets.Select(s => string.Join(' ', s).ToLowerInvariant())];
        Dictionary<int, string> models = [];
        Dictionary<int, string[]> modelParts = [];
        for (int i = 0; i < count; i++)
        {
            MaterialEntry entry = catalogue.Entries[i];
            _name[i] = entry.Name.ToLowerInvariant();
            _nameParts[i] = Parts(entry.Name);
            if (!models.TryGetValue(entry.File, out string? model))
            {
                string display = catalogue.ModelOf(entry);
                models[entry.File] = model = display.ToLowerInvariant();
                modelParts[entry.File] = Parts(display);
            }

            _model[i] = model;
            _modelParts[i] = modelParts[entry.File];
        }
    }

    public IReadOnlyList<MaterialMatch> Run(string query, IReadOnlyCollection<int>? shapeSkins, IReadOnlyCollection<string>? shapeAttributes, bool onlyCompatible, SamplerFilter? textures = null, MaterialTraits traits = MaterialTraits.None, OptionFilter? options = null)
    {
        bool[]? accepted = textures is null or { IsEmpty: true } ? null : [.. _catalogue.SamplerSets.Select(textures.Accepts)];
        string[] words = query.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        bool[] compatibleKind = new bool[_catalogue.Kinds.Count], optioned = [.. _catalogue.Kinds.Select(k => options?.Accepts(k) ?? true)];
        for (int k = 0; k < compatibleKind.Length; k++) compatibleKind[k] = Compatible(_catalogue.Kinds[k], shapeSkins, shapeAttributes);
        List<MaterialMatch> found = [];
        for (int i = 0; i < _catalogue.Entries.Count; i++)
        {
            bool compatible = compatibleKind[_catalogue.Entries[i].Kind];
            if (onlyCompatible && !compatible || !optioned[_catalogue.Entries[i].Kind]) continue;
            if (accepted is not null && !accepted[_catalogue.Entries[i].Samplers]) continue;
            if ((_catalogue.Entries[i].Traits & traits) != traits) continue;
            int score = Score(i, words);
            if (score >= 0) found.Add(new MaterialMatch(i, score, compatible));
        }

        found.Sort((a, b) =>
        {
            int c = b.Compatible.CompareTo(a.Compatible);
            if (c != 0) return c;
            c = b.Score.CompareTo(a.Score);
            return c != 0 ? c : string.CompareOrdinal(_name[a.Entry], _name[b.Entry]) is var n and not 0 ? n : a.Entry.CompareTo(b.Entry);
        });
        return found;
    }

    // Null counts are unknown and rule nothing out.
    public static bool Compatible(MaterialKind kind, IReadOnlyCollection<int>? skins, IReadOnlyCollection<string>? attributes) =>
        (skins is null || skins.All(skin => SkinFit.Target(kind.SkinCounts.Keys, skin) is not null)) && (attributes is null || VertexAttributes.Satisfied(kind.Attributes, attributes));

    // Words starting with @, or any word, are matched against model names.
    public IReadOnlyList<(string Model, int Materials)> Models(string query)
    {
        string[] words = [.. query.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(w => w.TrimStart('@', '#'))];
        Dictionary<string, int> counts = [];
        for (int i = 0; i < _catalogue.Entries.Count; i++)
        {
            if (!words.All(w => _model[i].Contains(w, StringComparison.Ordinal))) continue;
            string display = _catalogue.ModelOf(_catalogue.Entries[i]);
            counts[display] = counts.GetValueOrDefault(display) + 1;
        }

        return [.. counts.OrderBy(c => c.Key, StringComparer.OrdinalIgnoreCase).Select(c => (c.Key, c.Value))];
    }

    // -1 when any word matches nothing, else the sum of each word's best.
    private int Score(int i, string[] words)
    {
        int total = 0;
        foreach (string raw in words)
        {
            string word = raw.ToLowerInvariant();
            int best;
            if (word.StartsWith('@')) best = Field(word[1..], _model[i], _modelParts[i], 60);
            else if (word.StartsWith('#')) best = Described(i, word[1..]) ? 30 : -1;
            else
            {
                best = Math.Max(Field(word, _name[i], _nameParts[i], 100), Field(word, _model[i], _modelParts[i], 60));
                if (Described(i, word)) best = Math.Max(best, 20);
            }

            if (best < 0) return -1;
            total += best;
        }

        return total;
    }

    private bool Described(int i, string word) => _kind[_catalogue.Entries[i].Kind].Contains(word, StringComparison.Ordinal) || _samplers[_catalogue.Entries[i].Samplers].Contains(word, StringComparison.Ordinal);

    // A whole part of the name scores full weight, a part's start 70% of it, anywhere else 40%.
    private static int Field(string word, string whole, string[] parts, int weight)
    {
        if (word.Length == 0) return 0;
        if (parts.Contains(word)) return weight;
        if (parts.Any(p => p.StartsWith(word, StringComparison.Ordinal))) return weight * 7 / 10;
        return whole.Contains(word, StringComparison.Ordinal) ? weight * 4 / 10 : -1;
    }

    // Link_Child_Mt_Face2 splits into link, child, mt, face, 2.
    private static string[] Parts(string name)
    {
        List<string> parts = [];
        System.Text.StringBuilder part = new();
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (!char.IsLetterOrDigit(c) || (i > 0 && char.IsUpper(c) && char.IsLower(name[i - 1])))
            {
                if (part.Length > 0) parts.Add(part.ToString());
                part.Clear();
                if (!char.IsLetterOrDigit(c)) continue;
            }

            part.Append(char.ToLowerInvariant(c));
        }

        if (part.Length > 0) parts.Add(part.ToString());
        return [.. parts];
    }
}
