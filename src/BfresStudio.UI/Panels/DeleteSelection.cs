namespace BfresStudio.UI;

/// <summary>Deletes what is selected as one edit: a picked bone, else the selected objects (so a single undo brings them all back), else the picked material.</summary>
public static class DeleteSelection
{
    /// <summary>What <see cref="Run"/> would delete now, for the menu; null when there is nothing to delete.</summary>
    public static string? Target(StudioState state)
    {
        if (state.Document?.Editor is null) return null;
        if (state.Selection.Bone is not null) return "Bone";
        if (state.Selection.Shapes.Count > 0) return state.Selection.Shapes.Count == 1 ? "Object" : "Objects";
        return state.Selection.Material is not null ? "Material" : null;
    }

    public static void Run(StudioState state)
    {
        if (state.Document?.Editor is null) return;
        if (state.Selection.Bone is { } bone)
        {
            state.Edit(new DeleteBone(bone.Model, bone.Bone));
            return;
        }

        if (state.Selection.Shapes.Count > 0)
        {
            // Highest index first, so deleting one does not move the ones still to go.
            List<ModelEdit> edits = [.. state.Selection.Shapes.OrderByDescending(s => s.Model).ThenByDescending(s => s.Shape).Select(s => (ModelEdit)new DeleteShape(s.Model, s.Shape))];
            state.Edit(edits.Count == 1 ? edits[0] : new Batch($"Delete {edits.Count} Objects", edits));
            return;
        }

        if (state.Selection.Material is { } material) state.Edit(new DeleteMaterial(material.Model, material.Material));
    }
}
