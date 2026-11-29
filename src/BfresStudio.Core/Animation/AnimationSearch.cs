namespace BfresStudio;

/// <summary>The clips of one file that answer a search, and how well that file suits the model.</summary>
/// <remarks>
/// <see cref="Fits"/> holds, for each clip, the share of the bones it moves that the model has. <see cref="Kin"/> is higher the closer the file is to the model: more the more its name says it is the
/// model's, and most for a file the user opened.
/// </remarks>
public sealed record FoundAnimations(AnimationEntry Entry, IReadOnlyList<ClipEntry> Clips, IReadOnlyList<float> Fits, int Kin, float Best);

/// <summary>Finds the animations to list for a document.</summary>
/// <remarks>
/// A clip is judged by its skeleton, so it is found whether or not anything in the game names it for the model. Files the user opened come first and are listed whether or not they fit, since they were
/// asked for; then files named for the model, then the files whose clips fit best, then by name. The text, when there is any, has to be part of the clip's name or of its file's.
/// </remarks>
public static class AnimationSearch
{
    private const string Suffix = "_Animation";
    private const int Opened = 3;

    public static IReadOnlyList<FoundAnimations> Find(IEnumerable<AnimationEntry> entries, ModelDocument document, string text, bool onlyFitting, Func<string, bool>? opened = null)
    {
        HashSet<string> bones = [.. document.Models.SelectMany(m => m.Skeleton).Select(b => b.Name)];
        string model = Stem(document.Path);
        List<FoundAnimations> found = [];
        foreach (AnimationEntry entry in entries)
        {
            float[] rigs = [.. entry.Rigs.Select(r => SkeletonMatch.Fit(r, bones))];
            bool file = Path.GetFileName(entry.Path).Contains(text, StringComparison.OrdinalIgnoreCase), asked = opened?.Invoke(entry.Path) == true;
            List<ClipEntry> clips = [.. entry.Clips.Where(c => (asked || !onlyFitting || rigs[c.Rig] >= SkeletonMatch.Enough) && (file || c.Name.Contains(text, StringComparison.OrdinalIgnoreCase)))];
            if (clips.Count == 0) continue;
            float[] fits = [.. clips.Select(c => rigs[c.Rig])];
            found.Add(new FoundAnimations(entry, clips, fits, asked ? Opened : Kinship(Stem(entry.Path), model), fits.Max()));
        }

        return [.. found.OrderByDescending(f => f.Kin).ThenByDescending(f => f.Best).ThenBy(f => Path.GetFileName(f.Entry.Path), StringComparer.OrdinalIgnoreCase)];
    }

    // A file's name up to its first dot, without the ending that marks an animation file.
    private static string Stem(string path)
    {
        string name = Path.GetFileName(path);
        int dot = name.IndexOf('.');
        string stem = dot < 0 ? name : name[..dot];
        return stem.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase) ? stem[..^Suffix.Length] : stem;
    }

    // 2 for a file named for the model, 1 where one name carries on from the other (Player and Player_Demo), else 0.
    private static int Kinship(string file, string model)
    {
        if (file.Equals(model, StringComparison.OrdinalIgnoreCase)) return 2;
        bool carried = file.StartsWith(model + "_", StringComparison.OrdinalIgnoreCase) || model.StartsWith(file + "_", StringComparison.OrdinalIgnoreCase);
        return carried ? 1 : 0;
    }
}
