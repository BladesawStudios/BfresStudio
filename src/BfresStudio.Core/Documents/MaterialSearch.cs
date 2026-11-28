namespace BfresStudio;

/// <summary>One material that matched a search: its position in the catalogue's entries, how well it matched, and whether the model's vertex data can feed it.</summary>
public readonly record struct MaterialMatch(int Entry, int Score, bool Compatible);

/// <summary>Finds materials of the game's catalogue by what is typed (the material's name, the model it comes from, and its shader, options and samplers) and by the textures it is wanted to take.</summary>
/// <remarks>
/// <para>
/// Every word typed must match something, so each word narrows the list. A word matches the material's name or the model's name best when it is a whole part of it (parts are split at underscores, dots and
/// changes of case), a little less when it starts a part, and least when it is only inside one. A word that begins with <c>@</c> looks in the model's name only (<c>@Link</c>), one that begins with <c>#</c> in the
/// shader's description and the sampler names only. Materials a <see cref="SamplerFilter"/> does not accept are left out. Results are ordered compatible first, then by score, then by name; there is no limit on how many are returned.
/// </para>
/// <para>
/// A material is compatible when, for every object it is meant for, the game has its kind with a skin count that object can be given (<see cref="SkinFit"/>: the same count or a higher one within the object's vertex layout), as Prism decides it. The vertex attributes its shader reads must be ones the objects all have or the studio can make (<see cref="VertexAttributes"/>). With nothing given nothing is known and every material counts as compatible.
/// </para>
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

    public IReadOnlyList<MaterialMatch> Run(string query, IReadOnlyCollection<int>? shapeSkins, IReadOnlyCollection<string>? shapeAttributes, bool onlyCompatible, SamplerFilter? textures = null)
    {
        bool[]? accepted = textures is null or { IsEmpty: true } ? null : [.. _catalogue.SamplerSets.Select(textures.Accepts)];
        string[] words = query.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        bool[] compatibleKind = new bool[_catalogue.Kinds.Count];
        for (int k = 0; k < compatibleKind.Length; k++) compatibleKind[k] = Compatible(_catalogue.Kinds[k], shapeSkins, shapeAttributes);
        List<MaterialMatch> found = [];
        for (int i = 0; i < _catalogue.Entries.Count; i++)
        {
            bool compatible = compatibleKind[_catalogue.Entries[i].Kind];
            if (onlyCompatible && !compatible) continue;
            if (accepted is not null && !accepted[_catalogue.Entries[i].Samplers]) continue;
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

    /// <summary>Whether objects with these skin counts, all having these attributes, can be drawn with materials of a kind; what is null is not known and rules nothing out.</summary>
    public static bool Compatible(MaterialKind kind, IReadOnlyCollection<int>? skins, IReadOnlyCollection<string>? attributes) =>
        (skins is null || skins.All(skin => SkinFit.Target(kind.SkinCounts.Keys, skin) is not null)) && (attributes is null || VertexAttributes.Satisfied(kind.Attributes, attributes));

    /// <summary>The model names that match the words (those that begin with <c>@</c>, or any word against the model's name), with how many materials each has, for browsing by model.</summary>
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

    // -1 when some word matches nothing; otherwise the sum of the best each word does.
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

    // A whole part of the name is worth the full weight, a part's start 70% of it, and anywhere else 40%.
    private static int Field(string word, string whole, string[] parts, int weight)
    {
        if (word.Length == 0) return 0;
        if (parts.Contains(word)) return weight;
        if (parts.Any(p => p.StartsWith(word, StringComparison.Ordinal))) return weight * 7 / 10;
        return whole.Contains(word, StringComparison.Ordinal) ? weight * 4 / 10 : -1;
    }

    // "Link_Child_Mt_Face2" is link, child, mt, face, 2: split at anything that is not a letter or digit and at a change from lower to upper case.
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
