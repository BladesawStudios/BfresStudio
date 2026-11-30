namespace BfresStudio.Shaded.King;

/// <summary>The model a renderer has open, as it was last seen, and how it stands to the document.</summary>
/// <remarks>
/// A document it covers is drawn with it, and gives the shapes to draw, which stay those while a later document is not covered. A document that no model could be prepared for is remembered, so that it
/// is not tried again, until a document is covered.
/// </remarks>
internal sealed class OpenModel
{
    private ModelDocument? _covered, _refused;

    // What the open model was prepared from, or null while there is none.
    public PreparedState? State { get; private set; }

    // The names of the shapes to draw.
    public string[] Shapes { get; private set; } = [];

    // True when this is a model not seen before, which is the open one from now on.
    public bool TakeUp(PreparedState? loaded)
    {
        if (loaded is null || ReferenceEquals(loaded, State)) return false;
        (State, _covered, Shapes) = (loaded, null, loaded.Shapes);
        return true;
    }

    // True when the open model covers the document; pardons says that a refusal was forgotten with that.
    public bool Covers(ModelDocument document, out bool pardons)
    {
        pardons = false;
        if (ReferenceEquals(document, _covered)) return true;
        if (State?.Covers(document) != true) return false;
        pardons = _refused is not null;
        (_covered, _refused) = (document, null);
        Shapes = document.Models.Count > 0 ? [.. document.Models[0].Shapes.Select(s => s.Name)] : [];
        return true;
    }

    public void Refuse(ModelDocument document) => _refused = document;

    public bool Refused(ModelDocument document) => ReferenceEquals(document, _refused);

    public void Forget() => (State, _covered, _refused, Shapes) = (null, null, null, []);
}
