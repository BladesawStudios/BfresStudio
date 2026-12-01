namespace BfresStudio;

/// <summary>Works out what hiding in the view takes with it.</summary>
/// <remarks>A material goes unseen when all its shapes are hidden, and a bone is shown or hidden with the branch below it.</remarks>
public static class ViewVisibility
{
    // Hidden materials, plus those whose every shape is hidden.
    public static HashSet<MaterialSelection> UnseenMaterials(this ModelDocument document, IReadOnlySet<MaterialSelection> hidden, IReadOnlySet<ShapeSelection> hiddenShapes)
    {
        HashSet<MaterialSelection> unseen = [.. hidden];
        for (int m = 0; m < document.Models.Count; m++)
            foreach (var group in document.Models[m].Shapes.Select((shape, s) => (Shape: s, shape.MaterialIndex)).Where(s => s.MaterialIndex >= 0).GroupBy(s => s.MaterialIndex))
                if (group.All(s => hiddenShapes.Contains(new ShapeSelection(m, s.Shape)))) unseen.Add(new MaterialSelection(m, group.Key));
        return unseen;
    }

    // Safe against parent cycles.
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
