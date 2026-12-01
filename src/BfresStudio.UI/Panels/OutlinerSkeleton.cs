namespace BfresStudio.UI;

/// <summary>The Skeleton group of one model in the outliner: its bones in their hierarchy.</summary>
/// <remarks>Each bone's children follow it one level deeper, and its tooltip gives its local transform. A bone can be selected, renamed and hidden with the bones below it from its row.</remarks>
internal sealed class OutlinerSkeleton(StudioState state, OutlinerFolds folds, OutlinerRename rename, ViewEyes eyes)
{
    private const int OpenDepth = 1;

    // Returns how many bones matched the filter; the group is left out when the model has no bones or the filter leaves none.
    public int Draw(ModelData model, int m, string key, int depth)
    {
        IReadOnlyList<BoneData> bones = model.Skeleton;
        if (bones.Count == 0) return 0;
        bool[] show = Shown(bones);
        if (folds.Filtering && !show.Any(b => b)) return 0;
        string id = key + "/skeleton";
        int eye = eyes.Bones(m, Enumerable.Range(0, bones.Count));
        OutlinerHit hit = OutlinerRow.Draw(depth, id, OutlinerGlyph.Bone, "Skeleton", folds.Filtering ? $"{bones.Count(b => folds.Matches(b.Name))} of {bones.Count}" : bones.Count.ToString(), folds.IsOpen(id, true), false, null, eye: eye);
        if (hit.Eye) eyes.SetBones(Enumerable.Range(0, bones.Count).Select(b => new BoneSelection(m, b)), eye != 0);
        else if (hit.Toggled) folds.Toggle(id);
        return folds.IsOpen(id, true) ? Tree(m, bones, show, id, depth + 1) : 0;
    }

    private int Tree(int model, IReadOnlyList<BoneData> bones, bool[] show, string key, int depth)
    {
        List<int>[] children = new List<int>[bones.Count];
        List<int> roots = [];
        for (int i = 0; i < bones.Count; i++)
        {
            children[i] = [];
        }

        for (int i = 0; i < bones.Count; i++)
        {
            int parent = bones[i].Parent;
            if (parent >= 0 && parent < bones.Count && parent != i) children[parent].Add(i); else roots.Add(i);
        }

        int matched = 0;
        bool[] visited = new bool[bones.Count];
        void Walk(int i, int level)
        {
            if (visited[i]) return;
            visited[i] = true;
            if (!show[i]) return;
            List<int> kids = [.. children[i].Where(c => show[c])];
            string id = key + "/" + i;
            bool openByDefault = level - depth < OpenDepth;
            Bone(model, bones, i, id, level, kids.Count, openByDefault);
            if (folds.Matches(bones[i].Name)) matched++;
            if (kids.Count > 0 && folds.IsOpen(id, openByDefault))
                foreach (int c in kids) Walk(c, level + 1);
        }

        foreach (int root in roots) Walk(root, depth);
        return matched;
    }

    private void Bone(int model, IReadOnlyList<BoneData> bones, int i, string id, int level, int kids, bool openByDefault)
    {
        BoneData bone = bones[i];
        bool picked = state.Selection.Bone is { } selected && selected.Model == model && selected.Bone == i;
        if (rename.Draw(id, bone.Name, level, out string? newName))
        {
            if (newName is not null) state.Edit(new RenameBone(model, i, newName));
            return;
        }

        OutlinerHit hit = OutlinerRow.Draw(level, id, OutlinerGlyph.Bone, bone.Name, kids > 0 ? kids.ToString() : null, kids > 0 ? folds.IsOpen(id, openByDefault) : null, picked, Tip(bone), selectable: true, eye: eyes.Branch(model, bones, i));
        if (hit.Eye) eyes.SetBones(ViewVisibility.Branch(bones, i).Select(b => new BoneSelection(model, b)), eyes.Branch(model, bones, i) != 0);
        else if (hit.Toggled) folds.Toggle(id);
        else if (hit.Clicked) state.Selection.SelectBone(picked ? null : new BoneSelection(model, i));
        rename.Offer(id, bone.Name, picked, hit.Eye || hit.Toggled);
    }

    private static string Tip(BoneData bone) =>
        $"{bone.Name}\nPosition  {bone.Position.X:0.###}  {bone.Position.Y:0.###}  {bone.Position.Z:0.###}\nRotation  {bone.RotationDegrees.X:0.#}  {bone.RotationDegrees.Y:0.#}  {bone.RotationDegrees.Z:0.#}\nScale  {bone.Scale.X:0.###}  {bone.Scale.Y:0.###}  {bone.Scale.Z:0.###}";

    // A bone is shown when it matches the filter or one of its descendants does; with no filter every bone is.
    private bool[] Shown(IReadOnlyList<BoneData> bones)
    {
        bool[] show = new bool[bones.Count];
        for (int i = 0; i < bones.Count; i++)
        {
            if (!folds.Matches(bones[i].Name)) continue;
            // Walk up the parents, marking each; the guard stops a malformed file whose bones name each other.
            int at = i, guard = 0;
            while (at >= 0 && at < bones.Count && guard++ <= bones.Count)
            {
                if (show[at] && at != i) break;
                show[at] = true;
                int parent = bones[at].Parent;
                if (parent == at) break;
                at = parent;
            }
        }

        return show;
    }
}
