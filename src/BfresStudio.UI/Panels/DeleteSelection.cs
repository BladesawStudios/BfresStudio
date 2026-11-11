namespace BfresStudio.UI;

/// <summary>Deletes what is selected as one edit: a picked bone, else the selected objects (so a single undo brings them all back), else the picked material.</summary>
public static class DeleteSelection
{
    /// <summary>What <see cref="Run"/> would delete now, for the menu; null when there is nothing to delete.</summary>
    public static string? Target(StudioState state)
    {
        if (state.Document?.Editor is null) return null;
        if (state.SelectedBone is not null) return "Bone";
        if (state.SelectedShapes.Count > 0) return state.SelectedShapes.Count == 1 ? "Object" : "Objects";
        return state.SelectedMaterial is not null ? "Material" : null;
    }

    public static void Run(StudioState state)
    {
        if (state.Document?.Editor is null) return;
        if (state.SelectedBone is { } bone)
        {
            state.Edit(new DeleteBone(bone.Model, bone.Bone));
            return;
        }

        if (state.SelectedShapes.Count > 0)
        {
            // Highest index first, so deleting one does not move the ones still to go.
            List<ModelEdit> edits = [.. state.SelectedShapes.OrderByDescending(s => s.Model).ThenByDescending(s => s.Shape).Select(s => (ModelEdit)new DeleteShape(s.Model, s.Shape))];
            state.Edit(edits.Count == 1 ? edits[0] : new Batch($"Delete {edits.Count} Objects", edits));
            return;
        }

        if (state.SelectedMaterial is { } material) state.Edit(new DeleteMaterial(material.Model, material.Material));
    }
}
