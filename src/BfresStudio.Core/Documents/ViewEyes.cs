namespace BfresStudio;

/// <summary>The eyes of the open document's models, objects and bones: what each says is drawn, and what a click on it hides or shows.</summary>
/// <remarks>An eye is 1 when everything under it is drawn, 0 when nothing is, and 2 when some is. A bone counts as drawn only while the skeleton overlay is on.</remarks>
public sealed class ViewEyes(StudioState state)
{
    public static int Combine(IEnumerable<bool> shown)
    {
        bool any = false, all = true;
        foreach (bool one in shown)
        {
            any |= one;
            all &= one;
        }

        return all ? 1 : any ? 2 : 0;
    }

    public int Shapes(int model, IEnumerable<int> shapes) => Combine(shapes.Select(s => state.Visibility.IsShapeShown(model, s)));

    public int Bones(int model, IEnumerable<int> bones) =>
        !state.Viewport.ShowSkeleton ? 0 : Combine(bones.Select(b => !state.Visibility.ViewHiddenBones.Contains(new BoneSelection(model, b))));

    // A bone's eye follows its whole branch: closed when the skeleton or the bone itself is hidden, half when something below it is.
    public int Branch(int model, IReadOnlyList<BoneData> bones, int bone) =>
        !state.Viewport.ShowSkeleton || state.Visibility.ViewHiddenBones.Contains(new BoneSelection(model, bone)) ? 0 : Bones(model, ViewVisibility.Branch(bones, bone)) == 1 ? 1 : 2;

    // Showing bones turns the skeleton overlay on, so they appear.
    public void SetBones(IEnumerable<BoneSelection> bones, bool hide)
    {
        if (!hide) state.Viewport.ShowSkeleton = true;
        state.Visibility.SetBonesHidden(bones, hide);
    }

    // Models drawn: every shape and, when the skeleton overlay is on, every bone of them.
    public int Models(ModelDocument document, IEnumerable<int> models) =>
        Combine(models.SelectMany(m =>
        {
            int shapes = Shapes(m, Enumerable.Range(0, document.Models[m].Shapes.Count));
            return state.Viewport.ShowSkeleton
                ? new[] { shapes, Bones(m, Enumerable.Range(0, document.Models[m].Skeleton.Count)) }
                : [shapes];
        }).Select(e => e == 1));

    public void SetModels(ModelDocument document, IEnumerable<int> models, bool hide)
    {
        int[] chosen = [.. models];
        state.Visibility.SetShapesHidden(chosen.SelectMany(m => Enumerable.Range(0, document.Models[m].Shapes.Count).Select(s => new ShapeSelection(m, s))), hide);
        state.Visibility.SetBonesHidden(chosen.SelectMany(m => Enumerable.Range(0, document.Models[m].Skeleton.Count).Select(b => new BoneSelection(m, b))), hide);
    }
}
