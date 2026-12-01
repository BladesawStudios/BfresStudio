namespace BfresStudio.UI;

/// <summary>What the outliner's filter holds and which of its rows are open.</summary>
/// <remarks>A row is opened by default the first time it is seen, so a collapse sticks. While something is typed in the filter every row that can open is open.</remarks>
internal sealed class OutlinerFolds
{
    private readonly HashSet<string> _open = [], _seen = [];

    // What is typed in the filter; a field so that a text box writes into it.
    public string Filter = "";

    public bool Filtering => Filter.Length > 0;

    public bool Matches(string name) => !Filtering || name.Contains(Filter, StringComparison.OrdinalIgnoreCase);

    public bool IsOpen(string id, bool byDefault)
    {
        if (_seen.Add(id) && byDefault) _open.Add(id);
        return _open.Contains(id) || Filtering;
    }

    public void Toggle(string id)
    {
        if (!_open.Remove(id)) _open.Add(id);
    }
}
