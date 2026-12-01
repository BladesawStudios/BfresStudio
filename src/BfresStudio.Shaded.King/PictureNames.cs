namespace BfresStudio.Shaded.King;

/// <summary>What a picture of the open file takes from the document by name, model by model: its pose, the materials left out, and the parameters changed since it was prepared.</summary>
/// <remarks>
/// The answers are worked out when first asked for and kept until <see cref="Forget"/>, which a change of the document or of what was prepared calls for. <see cref="Version"/> counts the
/// changes, each a reason to draw the viewport again. It is used from the window's thread.
/// </remarks>
internal sealed class PictureNames
{
    private readonly Dictionary<int, NamedPose?> _posed = [];
    private HashSet<MaterialSelection> _hidden = [];
    private PosedFrame? _frame;
    private ModelDocument? _previewed;

    public int Version { get; private set; }

    public void Pose(PosedFrame? frame)
    {
        if (ReferenceEquals(frame, _frame)) return;
        _frame = frame;
        _posed.Clear();
        Version++;
    }

    public void Hide(IReadOnlyCollection<MaterialSelection> materials)
    {
        if (_hidden.SetEquals(materials)) return;
        _hidden = [.. materials];
        Version++;
    }

    // Takes the parameters from this document in place of the opened one until told otherwise; null goes back.
    public void Preview(ModelDocument? shown)
    {
        _previewed = shown;
        Forget();
    }

    public void Forget()
    {
        _posed.Clear();
        Version++;
    }

    // The pose to draw a model in, with its changed parameters; null when there is neither.
    public NamedPose? Posed(ModelDocument? document, PreparedState? prepared, int model)
    {
        if (_posed.TryGetValue(model, out NamedPose? known)) return known;
        NamedPose? pose = _frame is null || document is null ? null : NamedPose.Of(document, _frame, model);
        return _posed[model] = NamedPose.Over(pose, Changes(document, prepared, model));
    }

    // The document pictures show: the one previewed, else the opened one.
    public ModelDocument? Shown(ModelDocument? opened) => _previewed ?? opened;

    // The names of the materials of a model left out, as the document is now and its pose has them.
    public string[] Hidden(ModelDocument? document, PreparedState? prepared, int model)
    {
        if (document is null || (uint)model >= (uint)document.Models.Count) return [];
        IReadOnlyList<MaterialData> materials = document.Models[model].Materials;
        HashSet<string> hidden = [.. _hidden.Where(h => h.Model == model && (uint)h.Material < (uint)materials.Count).Select(h => materials[h.Material].Name)];
        foreach (var (material, seen) in Posed(document, prepared, model)?.Visibility ?? new Dictionary<string, bool>())
            if (seen) hidden.Remove(material);
            else hidden.Add(material);
        return [.. hidden];
    }

    private List<NamedWrite> Changes(ModelDocument? document, PreparedState? prepared, int model) =>
        prepared is not null && Shown(document) is { } shown && (uint)model < (uint)shown.Models.Count ? prepared.Changes(shown.Models[model]) : [];
}
