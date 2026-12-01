namespace BfresStudio;

/// <summary>Which shapes and bones of a model hang together, for the eyes of the outliner.</summary>
public static class ViewVisibility
{
    /// <summary>The materials a renderer that hides by material leaves out: the hidden ones, and each one whose every shape is hidden.</summary>
    public static HashSet<MaterialSelection> UnseenMaterials(this ModelDocument document, IReadOnlySet<MaterialSelection> hidden, IReadOnlySet<ShapeSelection> hiddenShapes)
    {
        HashSet<MaterialSelection> unseen = [.. hidden];
        for (int m = 0; m < document.Models.Count; m++)
            foreach (var group in document.Models[m].Shapes.Select((shape, s) => (Shape: s, shape.MaterialIndex)).Where(s => s.MaterialIndex >= 0).GroupBy(s => s.MaterialIndex))
                if (group.All(s => hiddenShapes.Contains(new ShapeSelection(m, s.Shape)))) unseen.Add(new MaterialSelection(m, group.Key));
        return unseen;
    }

    /// <summary>The bone and every bone below it, in a model's skeleton; a malformed file whose bones name each other does not loop.</summary>
    public static List<int> Branch(IReadOnlyList<BoneData> bones, int root)
    {
        List<int> result = [];
        HashSet<int> seen = [];
        Stack<int> pending = new([root]);
        while (pending.Count > 0)
        {
            int at = pending.Pop();
            if (!seen.Add(at)) continue;
            result.Add(at);
            for (int i = 0; i < bones.Count; i++)
                if (bones[i].Parent == at && i != at) pending.Push(i);
        }

        return result;
    }
}
