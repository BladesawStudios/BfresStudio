namespace BfresStudio;

/// <summary>The question about unsaved changes that comes before something would lose them.</summary>
/// <remarks>
/// <see cref="Guard"/> runs an action at once, or holds it as <see cref="Pending"/> while the open file has changes that are not written. Saving runs the action after the write, which the app reports through
/// <see cref="Saved"/>; going on without saving leaves the file marked unsaved until the action replaces it.
/// </remarks>
public sealed class UnsavedQuestion(StudioState state)
{
    private Action? _afterSave;

    // Null when nothing is asked.
    public Action? Pending { get; private set; }

    public void Guard(Action proceed)
    {
        if (!state.Dirty) proceed();
        else Pending = proceed;
    }

    // Asks about each tab with changes in turn, bringing it forward, and goes on once none is left to ask about.
    public void GuardAll(Action proceed) => Next(proceed, []);

    private void Next(Action proceed, HashSet<FileTab> skipped)
    {
        FileTab? dirty = state.Tabs.All.FirstOrDefault(t => t.Dirty && !skipped.Contains(t));
        if (dirty is null)
        {
            proceed();
            return;
        }

        state.Show(dirty);
        Pending = () =>
        {
            skipped.Add(dirty);
            Next(proceed, skipped);
        };
    }

    public void Answer(UnsavedAnswer answer)
    {
        Action? proceed = Pending;
        Pending = null;
        if (proceed is null || answer == UnsavedAnswer.Cancel) return;
        if (answer == UnsavedAnswer.Discard)
        {
            proceed();
            return;
        }

        _afterSave = proceed;
        state.RequestSave();
    }

    // After a successful write, what was waiting carries on.
    public void Saved(bool ok)
    {
        Action? next = _afterSave;
        _afterSave = null;
        if (!ok) return;
        state.Document?.Editor?.MarkSaved();
        next?.Invoke();
    }
}
