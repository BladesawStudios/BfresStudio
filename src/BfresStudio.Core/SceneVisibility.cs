namespace BfresStudio;

/// <summary>What of the open document is not drawn: the materials whose visible bit is clear, and the shapes and bones hidden from the view with the eyes of the outliner.</summary>
/// <remarks>
/// Hiding from the view writes nothing to the file and undo does not touch it; a material's visible bit is set by an edit. What is hidden from the view is named by position, so an edit that moves the
/// positions shows it again. The renderer of the Shaded mode is told which materials it leaves out after every change.
/// </remarks>
public sealed class SceneVisibility(StudioState state)
{
    private readonly HashSet<ShapeSelection> _shapes = [];
    private readonly HashSet<BoneSelection> _bones = [];
    private HashSet<MaterialSelection> _hidden = [];

    // Materials whose visible bit is clear.
    public IReadOnlySet<MaterialSelection> HiddenMaterials => _hidden;

    public IReadOnlySet<ShapeSelection> ViewHiddenShapes => _shapes;

    // Each with the bones below it.
    public IReadOnlySet<BoneSelection> ViewHiddenBones => _bones;

    public event Action? ViewChanged;

    public bool IsShapeShown(int model, int shape) =>
        !_shapes.Contains(new ShapeSelection(model, shape)) && !(state.Document is { } d && (uint)model < (uint)d.Models.Count && (uint)shape < (uint)d.Models[model].Shapes.Count && IsHidden(model, d.Models[model].Shapes[shape].MaterialIndex));

    public bool IsHidden(int model, int material) => _hidden.Contains(new MaterialSelection(model, material));

    // Done as an edit of the visible bit, so it undoes.
    public void SetMaterialHidden(int model, int material, bool hidden) => state.Edit(new SetMaterialVisible(model, material, !hidden));

    // Also sets a cleared visible bit, so the shape really appears.
    public void SetShapesHidden(IEnumerable<ShapeSelection> shapes, bool hidden)
    {
        List<ModelEdit> unhide = [];
        foreach (ShapeSelection shape in shapes)
        {
            if (hidden) _shapes.Add(shape);
            else
            {
                _shapes.Remove(shape);
                if (state.Document is { } d && (uint)shape.Model < (uint)d.Models.Count && (uint)shape.Shape < (uint)d.Models[shape.Model].Shapes.Count)
                {
                    int material = d.Models[shape.Model].Shapes[shape.Shape].MaterialIndex;
                    if (IsHidden(shape.Model, material) && !unhide.Any(e => e is SetMaterialVisible v && v.Model == shape.Model && v.Material == material)) unhide.Add(new SetMaterialVisible(shape.Model, material, true));
                }
            }
        }

        if (unhide.Count > 0) state.Edit(unhide.Count == 1 ? unhide[0] : new Batch("Show Materials", unhide));
        ViewApplied();
    }

    // The caller includes the bones below when it means a branch.
    public void SetBonesHidden(IEnumerable<BoneSelection> bones, bool hidden)
    {
        foreach (BoneSelection bone in bones)
            if (hidden) _bones.Add(bone); else _bones.Remove(bone);
        ViewApplied();
    }

    internal HiddenMemo Remember() => new([.. _shapes], [.. _bones]);

    internal void Recall(HiddenMemo? memo)
    {
        ShowAll();
        foreach (ShapeSelection shape in memo?.Shapes ?? []) _shapes.Add(shape);
        foreach (BoneSelection bone in memo?.Bones ?? []) _bones.Add(bone);
    }

    internal void ShowAll()
    {
        _shapes.Clear();
        _bones.Clear();
    }

    // Drops view-hidden items whose positions an edit moved.
    internal void Follow(ModelDocument previous, ModelDocument next)
    {
        if (!next.Models.Select(m => m.Shapes.Count).SequenceEqual(previous.Models.Select(m => m.Shapes.Count))) _shapes.Clear();
        if (!next.Models.Select(m => m.Skeleton.Count).SequenceEqual(previous.Models.Select(m => m.Skeleton.Count))) _bones.Clear();
    }

    internal void Refresh()
    {
        _hidden = [];
        if (state.Document is { } document)
            for (int m = 0; m < document.Models.Count; m++)
                for (int i = 0; i < document.Models[m].Materials.Count; i++)
                    if (!document.Models[m].Materials[i].Visible) _hidden.Add(new MaterialSelection(m, i));
        // The game renderers hide by material: bit clear, or every shape of it hidden.
        state.Shaded?.SetHiddenMaterials(state.Document?.UnseenMaterials(_hidden, _shapes) ?? []);
    }

    private void ViewApplied()
    {
        Refresh();
        ViewChanged?.Invoke();
    }
}
