namespace BfresStudio.Import;

/// <summary>The edits made to a file, those taken back, and which one was last when the file was written.</summary>
/// <remarks>
/// Each step keeps the document before its edit and what the edit did to the file, so undo and redo never look at the document to work out what to do. <see cref="Dirty"/> compares the last step with the
/// one that was last when the file was written, so undoing back to the saved state is clean again and a new edit after an undo never looks clean.
/// </remarks>
internal sealed class EditHistory
{
    private sealed record Step(ModelEdit Edit, ModelDocument Before, FileChange Change);

    private readonly List<Step> _undo = [], _redo = [];
    private Step? _saved;

    private Step? Last => _undo.Count == 0 ? null : _undo[^1];

    public string? UndoLabel => Last?.Edit.Label;

    public string? RedoLabel => _redo.Count == 0 ? null : _redo[^1].Edit.Label;

    public IReadOnlyList<string> UndoLabels => [.. _undo.AsEnumerable().Reverse().Select(s => s.Edit.Label)];

    public IReadOnlyList<string> RedoLabels => [.. _redo.AsEnumerable().Reverse().Select(s => s.Edit.Label)];

    public bool Dirty => !ReferenceEquals(Last, _saved);

    public void MarkSaved() => _saved = Last;

    public void Add(ModelEdit edit, ModelDocument before, FileChange change)
    {
        _undo.Add(new Step(edit, before, change));
        _redo.Clear();
    }

    public ModelDocument Undo()
    {
        Step step = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        step.Change.Revert();
        _redo.Add(step);
        return step.Before;
    }

    public ModelDocument Redo()
    {
        Step step = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        step.Change.Reapply();
        _undo.Add(step);
        return step.Change.After;
    }
}
