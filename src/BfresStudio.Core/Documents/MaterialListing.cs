namespace BfresStudio;

/// <summary>The materials of a game's catalogue as the user has asked to see them: searched, narrowed to a model, and counted by model.</summary>
/// <remarks>
/// <see cref="Refresh"/> searches again only when what it depends on has changed. A picked material is let go when something asked of the list leaves it out, and kept when it only stops suiting the objects
/// it is meant for. Another catalogue starts the picking and narrowing over; what is typed stays.
/// </remarks>
public sealed class MaterialListing
{
    // What the list was last made from: what the user asked of it, and what was searched for with that.
    private (string Text, string Textures, bool Only, string? Model) _lastAsked;
    private (string Text, string Textures, bool Only, string Objects) _lastFound;
    private MaterialCatalogue? _catalogue;
    private MaterialSearch? _search;
    private IReadOnlyList<MaterialMatch> _found = [];
    private List<MaterialMatch> _matches = [];
    private List<(string Name, int Count)> _models = [];

    // What is typed; a field so that a text box writes into it.
    public string Filter = "";

    public SamplerFilter Textures { get; } = new();

    public bool OnlyCompatible { get; set; } = true;

    // The model the list is narrowed to, or null for all of them.
    public string? Model { get; set; }

    // The position in the catalogue of the picked material, or -1.
    public int Picked { get; set; } = -1;

    public IReadOnlyList<MaterialMatch> Matches => _matches;

    // The models the search found materials in, each with how many.
    public IReadOnlyList<(string Name, int Count)> Models => _models;

    public bool HasPick(MaterialCatalogue catalogue) => Picked >= 0 && Picked < catalogue.Entries.Count;

    // Starts a new round of browsing.
    public void Reset()
    {
        Picked = -1;
        (_lastAsked, _lastFound) = (default, default);
        OnlyCompatible = true;
        Model = null;
    }

    // Takes up a catalogue; true when it is another than the one before.
    public bool Read(MaterialCatalogue catalogue)
    {
        if (ReferenceEquals(_catalogue, catalogue)) return false;
        _catalogue = catalogue;
        _search = new MaterialSearch(catalogue);
        (_lastAsked, _lastFound) = (default, default);
        Picked = -1;
        Model = null;
        Textures.Clear();
        return true;
    }

    // The skin counts and vertex attributes are those of the objects the material is for, or null when none says.
    public void Refresh(IReadOnlyList<int>? skins, IReadOnlyList<string>? attributes)
    {
        if (_catalogue is not { } catalogue) return;
        string textures = Textures.Key;
        (string, string, bool, string?) asked = (Filter, textures, OnlyCompatible, Model);
        (string, string, bool, string) found = (Filter, textures, OnlyCompatible && skins is not null, string.Join(',', skins ?? []) + "|" + string.Join(',', attributes ?? []));
        bool narrowed = asked != _lastAsked, search = found != _lastFound;
        if (!narrowed && !search) return;
        if (search) _found = _search!.Run(Filter, skins, attributes, found.Item3, Textures);
        (_lastAsked, _lastFound) = (asked, found);
        Narrow(catalogue);
        if (narrowed && Picked >= 0 && !_matches.Any(m => m.Entry == Picked)) Picked = -1;
    }

    private void Narrow(MaterialCatalogue catalogue)
    {
        Dictionary<string, int> models = [];
        _matches = [];
        foreach (MaterialMatch match in _found)
        {
            string model = catalogue.ModelOf(catalogue.Entries[match.Entry]);
            models[model] = models.GetValueOrDefault(model) + 1;
            if (Model is null || model == Model) _matches.Add(match);
        }

        _models = [.. models.OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase).Select(m => (m.Key, m.Value))];
    }
}
