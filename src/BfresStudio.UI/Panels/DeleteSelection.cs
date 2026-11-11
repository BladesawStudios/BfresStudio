namespace BfresStudio.UI;

/// <summary>Deletes the selected objects as one edit, so a single undo brings them all back.</summary>
public static class DeleteSelection
{
    public static void Run(StudioState state)
    {
        if (state.SelectedShapes.Count == 0 || state.Document?.Editor is null) return;
        // Highest index first, so deleting one does not move the ones still to go.
        List<ModelEdit> edits = [.. state.SelectedShapes.OrderByDescending(s => s.Model).ThenByDescending(s => s.Shape).Select(s => (ModelEdit)new DeleteShape(s.Model, s.Shape))];
        state.Edit(edits.Count == 1 ? edits[0] : new Batch($"Delete {edits.Count} Objects", edits));
    }
}
