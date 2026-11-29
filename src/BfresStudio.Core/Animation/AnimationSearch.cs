namespace BfresStudio;

/// <summary>The clips of one file that answer a search, and how well that file suits the model.</summary>
/// <remarks>
/// <see cref="Fits"/> holds, for each clip, the share of the bones or materials it moves that the model has. <see cref="Kin"/> is higher the closer the file is to the model: more the more its name says it is the
/// model's, and most for a file the user opened.
/// </remarks>
public sealed record FoundAnimations(AnimationEntry Entry, IReadOnlyList<ClipEntry> Clips, IReadOnlyList<float> Fits, int Kin, float Best);

/// <summary>Finds the animations to list for a document.</summary>
/// <remarks>
/// A clip is judged by the names of the bones or materials it moves, so it is found whether or not anything in the game names it for the model. A material clip of a file named for the model fits with any one
/// of the model's materials, since such a file serves every variant of the model. The open file's own clips and the files the user opened come first and are listed whether or not they fit, since they were asked
/// for; then files named for the model, then the files whose clips fit best, then by name. The text, when there is any, has to be part of the clip's name or of its file's, and a kind, when one is given, has to be
/// the clip's.
/// </remarks>
public static class AnimationSearch
{
    private const string Suffix = "_Animation";
    private const int Opened = 3, Namesake = 2;

    public static IReadOnlyList<FoundAnimations> Find(IEnumerable<AnimationEntry> entries, ModelDocument document, string text, bool onlyFitting, Func<string, bool>? opened = null, ClipKind? kind = null)
    {
        HashSet<string> bones = [.. document.Models.SelectMany(m => m.Skeleton).Select(b => b.Name)];
        HashSet<string> materials = [.. document.Models.SelectMany(m => m.Materials).Select(m => m.Name)];
        string model = Stem(document.Path);
        List<FoundAnimations> found = [];
        foreach (AnimationEntry entry in entries)
        {
            // Each list of names is judged once against the bones and once against the materials, as clips of either call for it.
            Dictionary<(int, bool), float> judged = [];
            float Fitted(ClipEntry clip)
            {
                bool named = clip.Kind.MovesMaterials();
                if (!judged.TryGetValue((clip.Rig, named), out float fit)) judged[(clip.Rig, named)] = fit = SkeletonMatch.Fit(entry.Rigs[clip.Rig], named ? materials : bones);
                return fit;
            }

            bool file = Path.GetFileName(entry.Path).Contains(text, StringComparison.OrdinalIgnoreCase);
            bool asked = entry.Path.Equals(document.Path, StringComparison.OrdinalIgnoreCase) || opened?.Invoke(entry.Path) == true;
            int kin = asked ? Opened : Kinship(Stem(entry.Path), model);
            bool Suits(ClipEntry clip) => Fitted(clip) is var fit && (fit >= SkeletonMatch.Enough || (kin == Namesake && fit > 0 && clip.Kind.MovesMaterials()));

            List<ClipEntry> clips = [.. entry.Clips.Where(c => (kind is null || c.Kind == kind) && (file || c.Name.Contains(text, StringComparison.OrdinalIgnoreCase)) && (asked || !onlyFitting || Suits(c)))];
            if (clips.Count == 0) continue;
            float[] fits = [.. clips.Select(Fitted)];
            found.Add(new FoundAnimations(entry, clips, fits, kin, fits.Max()));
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
        if (file.Equals(model, StringComparison.OrdinalIgnoreCase)) return Namesake;
        bool carried = file.StartsWith(model + "_", StringComparison.OrdinalIgnoreCase) || model.StartsWith(file + "_", StringComparison.OrdinalIgnoreCase);
        return carried ? 1 : 0;
    }
}
