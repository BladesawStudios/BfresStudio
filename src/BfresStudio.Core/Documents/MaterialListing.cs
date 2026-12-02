namespace BfresStudio;

/// <summary>The materials of a game's catalogue as the user has asked to see them: searched, narrowed to a model, asked for by render state and shader options, and counted by model.</summary>
/// <remarks>
/// <see cref="Refresh"/> searches again only when what it depends on has changed. A picked material is let go when something asked of the list leaves it out, and kept when it only stops suiting the objects
/// it is meant for. Another catalogue starts the picking and narrowing over; what is typed stays.
/// </remarks>
public sealed class MaterialListing
{
    private (string Text, string Textures, bool Only, string? Model, MaterialTraits Traits, string Options) _lastAsked;
    private (string Text, string Textures, bool Only, string Objects, MaterialTraits Traits, string Options) _lastFound;
    private MaterialCatalogue? _catalogue;
    private MaterialSearch? _search;
    private IReadOnlyList<MaterialMatch> _found = [];
    private List<MaterialMatch> _matches = [];
    private List<(string Name, int Count)> _models = [];

    // A field, so a text box can write to it.
    public string Filter = "";

    public SamplerFilter Textures { get; } = new();

    // What the render state of a material has to do; none asks nothing.
    public MaterialTraits Traits { get; set; }

    public OptionFilter Options { get; } = new();

    public bool OnlyCompatible { get; set; } = true;

    // Null for all models.
    public string? Model { get; set; }

    // -1 for none.
    public int Picked { get; set; } = -1;

    public IReadOnlyList<MaterialMatch> Matches => _matches;

    public IReadOnlyList<(string Name, int Count)> Models => _models;

    public bool HasPick(MaterialCatalogue catalogue) => Picked >= 0 && Picked < catalogue.Entries.Count;

    public void Reset()
    {
        Picked = -1;
        (_lastAsked, _lastFound) = (default, default);
        OnlyCompatible = true;
        Model = null;
        Traits = MaterialTraits.None;
        Options.Clear();
    }

    // True when the catalogue changed.
    public bool Read(MaterialCatalogue catalogue)
    {
        if (ReferenceEquals(_catalogue, catalogue)) return false;
        _catalogue = catalogue;
        _search = new MaterialSearch(catalogue);
        (_lastAsked, _lastFound) = (default, default);
        Picked = -1;
        Model = null;
        Traits = MaterialTraits.None;
        Options.Clear();
        Textures.Clear();
        return true;
    }

    // Skin counts and vertex attributes of the target objects, or null.
    public void Refresh(IReadOnlyList<int>? skins, IReadOnlyList<string>? attributes)
    {
        if (_catalogue is not { } catalogue) return;
        string textures = Textures.Key;
        (string, string, bool, string?, MaterialTraits, string) asked = (Filter, textures, OnlyCompatible, Model, Traits, Options.Key);
        (string, string, bool, string, MaterialTraits, string) found = (Filter, textures, OnlyCompatible && skins is not null, string.Join(',', skins ?? []) + "|" + string.Join(',', attributes ?? []), Traits, Options.Key);
        bool narrowed = asked != _lastAsked, search = found != _lastFound;
        if (!narrowed && !search) return;
        if (search) _found = _search!.Run(Filter, skins, attributes, found.Item3, Textures, Traits, Options);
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
