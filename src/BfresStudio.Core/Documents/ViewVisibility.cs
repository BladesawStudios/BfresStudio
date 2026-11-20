namespace BfresStudio;

/// <summary>Which shapes and bones of a model hang together, for the eyes of the outliner.</summary>
public static class ViewVisibility
{
    /// <summary>The shapes of the first model with the material each one uses.</summary>
    public static IEnumerable<(int Shape, int Material)> Shapes0(this ModelDocument document) =>
        document.Models[0].Shapes.Select((shape, index) => (index, shape.MaterialIndex));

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
