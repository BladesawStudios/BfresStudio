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

    // The materials whose visible bit is clear in the file, which are not drawn.
    public IReadOnlySet<MaterialSelection> HiddenMaterials => _hidden;

    public IReadOnlySet<ShapeSelection> ViewHiddenShapes => _shapes;

    // The bones hidden from the view, each with the bones below it.
    public IReadOnlySet<BoneSelection> ViewHiddenBones => _bones;

    // Raised when the shapes or bones hidden from the view changed.
    public event Action? ViewChanged;

    // True when the shape is drawn: not hidden from the view and its material's visible bit is set.
    public bool IsShapeShown(int model, int shape) =>
        !_shapes.Contains(new ShapeSelection(model, shape)) && !(state.Document is { } d && (uint)model < (uint)d.Models.Count && (uint)shape < (uint)d.Models[model].Shapes.Count && IsHidden(model, d.Models[model].Shapes[shape].MaterialIndex));

    public bool IsHidden(int model, int material) => _hidden.Contains(new MaterialSelection(model, material));

    // Shows or hides every shape that uses the material by setting its visible bit, as an edit that undoes.
    public void SetMaterialHidden(int model, int material, bool hidden) => state.Edit(new SetMaterialVisible(model, material, !hidden));

    // Showing a shape whose material has its visible bit clear sets the bit again, so the shape actually appears.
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

    // The caller names a bone together with the bones below it when it means the branch.
    public void SetBonesHidden(IEnumerable<BoneSelection> bones, bool hidden)
    {
        foreach (BoneSelection bone in bones)
            if (hidden) _bones.Add(bone); else _bones.Remove(bone);
        ViewApplied();
    }

    // Shows everything hidden from the view, as another file has it.
    internal void ShowAll()
    {
        _shapes.Clear();
        _bones.Clear();
    }

    // Takes back what is hidden from the view where an edit moved the positions it is named by.
    internal void Follow(ModelDocument previous, ModelDocument next)
    {
        if (!next.Models.Select(m => m.Shapes.Count).SequenceEqual(previous.Models.Select(m => m.Shapes.Count))) _shapes.Clear();
        if (!next.Models.Select(m => m.Skeleton.Count).SequenceEqual(previous.Models.Select(m => m.Skeleton.Count))) _bones.Clear();
    }

    // Reads the hidden materials from the document as it is now.
    internal void Refresh()
    {
        _hidden = [];
        if (state.Document is { } document)
            for (int m = 0; m < document.Models.Count; m++)
                for (int i = 0; i < document.Models[m].Materials.Count; i++)
                    if (!document.Models[m].Materials[i].Visible) _hidden.Add(new MaterialSelection(m, i));
        // The game's renderer hides by material: one is hidden there when its bit is clear or when every shape that uses it is hidden from the view.
        state.Shaded?.SetHiddenMaterials(state.Document?.UnseenMaterials(_hidden, _shapes) ?? []);
    }

    private void ViewApplied()
    {
        Refresh();
        ViewChanged?.Invoke();
    }
}
