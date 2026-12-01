namespace BfresStudio;

/// <summary>What is selected in the open document: shapes, a bone and a material.</summary>
/// <remarks>
/// A shape and a bone are never selected at once. Selecting a shape selects the material it uses, and selecting a material selects all the shapes that use it. A pick of something whose position an edit
/// moved is dropped.
/// </remarks>
public sealed class SceneSelection(StudioState state)
{
    private readonly HashSet<ShapeSelection> _shapes = [];

    // The shape the details show: the one picked, or the first of those a material selected.
    public ShapeSelection? Shape { get; private set; }

    public IReadOnlySet<ShapeSelection> Shapes => _shapes;

    public BoneSelection? Bone { get; private set; }

    public MaterialSelection? Material { get; set; }

    // The position of the model the selection is in, or 0 with nothing selected: the one a command means unless the user picks another.
    public int Model => Shape?.Model ?? Bone?.Model ?? Material?.Model ?? 0;

    public void SelectShape(ShapeSelection? selection)
    {
        Shape = selection;
        _shapes.Clear();
        if (selection is { } one) _shapes.Add(one);
        if (selection is not null) Bone = null;
        if (selection is not { } s || state.Document is not { } document) return;
        ModelData model = document.Models[s.Model];
        int material = model.Shapes[s.Shape].MaterialIndex;
        if (material >= 0 && material < model.Materials.Count) Material = new MaterialSelection(s.Model, material);
    }

    public void SelectMaterial(MaterialSelection selection)
    {
        Material = selection;
        Bone = null;
        _shapes.Clear();
        Shape = null;
        if (state.Document is not { } document) return;
        ModelData model = document.Models[selection.Model];
        for (int s = 0; s < model.Shapes.Count; s++)
            if (model.Shapes[s].MaterialIndex == selection.Material)
            {
                ShapeSelection shape = new(selection.Model, s);
                _shapes.Add(shape);
                Shape ??= shape;
            }
    }

    public void SelectBone(BoneSelection? selection)
    {
        Bone = selection;
        if (selection is not null)
        {
            Shape = null;
            _shapes.Clear();
        }
    }

    internal void Clear()
    {
        Shape = null;
        _shapes.Clear();
        Bone = null;
        Material = null;
    }

    // A material or bone that went (or came back) moves the ones after it, so a pick of either is dropped rather than left on the wrong one; so are the shapes when theirs moved.
    internal void Follow(ModelDocument previous, ModelDocument next)
    {
        if (!next.Models.Select(m => m.Materials.Count).SequenceEqual(previous.Models.Select(m => m.Materials.Count))) Material = null;
        if (!next.Models.Select(m => m.Skeleton.Count).SequenceEqual(previous.Models.Select(m => m.Skeleton.Count))) Bone = null;
        if (!next.Models.Select(m => m.Shapes.Count).SequenceEqual(previous.Models.Select(m => m.Shapes.Count)))
        {
            Shape = null;
            _shapes.Clear();
        }
    }
}
