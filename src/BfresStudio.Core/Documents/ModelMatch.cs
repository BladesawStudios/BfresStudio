namespace BfresStudio;

/// <summary>Which of a file's models something made elsewhere is meant for, told by the names it shares with each.</summary>
/// <remarks>The models of one file may share most of their names, so among those that do as well as each other the one the user has in hand is taken.</remarks>
public static class ModelMatch
{
    // The model with the most objects among the names, then the most bones; the preferred one where it does as well as any, else the first that does.
    public static int Best(ModelDocument document, IReadOnlySet<string> names, int preferred)
    {
        (int Objects, int Bones)[] scores = [.. document.Models.Select(m => (m.Shapes.Count(s => names.Contains(s.Name)), m.Skeleton.Count(b => names.Contains(b.Name))))];
        if (scores.Length == 0) return 0;
        var best = scores.Max();
        return (uint)preferred < (uint)scores.Length && scores[preferred] == best ? preferred : Array.IndexOf(scores, best);
    }

    // The same for a model read from a file: by the names of its meshes and bones.
    public static int Best(ModelDocument document, ImportedModel imported, int preferred) =>
        Best(document, imported.Meshes.Select(m => m.Name).Concat(imported.Bones.Select(b => b.Name)).ToHashSet(StringComparer.Ordinal), preferred);
}
