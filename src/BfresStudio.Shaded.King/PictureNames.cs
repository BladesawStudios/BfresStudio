namespace BfresStudio.Shaded.King;

/// <summary>What a picture of the open model takes from the document by name: its pose, the materials left out, and the parameters changed since the model was prepared.</summary>
/// <remarks>
/// The answers are worked out when first asked for and kept until <see cref="Forget"/>, which a change of the document or of what the model was prepared from calls for. <see cref="Version"/> counts the
/// changes, each a reason to draw the viewport again. It is used from the window's thread.
/// </remarks>
internal sealed class PictureNames
{
    private int[] _hidden = [];
    private PosedFrame? _frame;
    private NamedPose? _posed;
    private List<NamedWrite>? _changes;
    private ModelDocument? _previewed;

    public int Version { get; private set; }

    public void Pose(PosedFrame? frame)
    {
        if (ReferenceEquals(frame, _frame)) return;
        (_frame, _posed) = (frame, null);
        Version++;
    }

    public void Hide(IReadOnlyCollection<int> materials)
    {
        if (materials.Count == _hidden.Length && materials.All(_hidden.Contains)) return;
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
        (_posed, _changes) = (null, null);
        Version++;
    }

    // The pose to draw in, with the changed parameters; null when there is neither.
    public NamedPose? Posed(ModelDocument? document, PreparedState? prepared) =>
        _posed ??= NamedPose.Over(_frame is null || document is null ? null : NamedPose.Of(document, _frame), Changes(document, prepared));

    // The document pictures show: the one previewed, else the opened one.
    public ModelDocument? Shown(ModelDocument? opened) => _previewed ?? opened;

    // The names of the materials of the first model left out, as the document is now and its pose has them.
    public string[] Hidden(ModelDocument? document, PreparedState? prepared)
    {
        if (document is not { Models.Count: > 0 }) return [];
        ModelData model = document.Models[0];
        HashSet<string> hidden = [.. _hidden.Where(i => (uint)i < (uint)model.Materials.Count).Select(i => model.Materials[i].Name)];
        foreach (var (material, seen) in Posed(document, prepared)?.Visibility ?? new Dictionary<string, bool>())
            if (seen) hidden.Remove(material);
            else hidden.Add(material);
        return [.. hidden];
    }

    private List<NamedWrite> Changes(ModelDocument? document, PreparedState? prepared) =>
        _changes ??= prepared is not null && Shown(document) is { Models.Count: > 0 } shown ? ParameterChanges.Between(prepared.Materials, shown.Models[0].Materials) : [];
}
