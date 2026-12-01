namespace BfresStudio;

/// <summary>Which clips a search lists for a model.</summary>
/// <remarks><see cref="Used"/> lists what the game loads for the model, <see cref="Fitting"/> adds every clip that suits its bones or materials, and <see cref="All"/> lists every clip.</remarks>
public enum ClipScope
{
    Used,
    Fitting,
    All,
}

/// <summary>The clips of one file that answer a search, and how near that file is to the model.</summary>
/// <remarks>
/// <see cref="Fits"/> holds, for each clip, the share of the bones or materials it moves that the model has. <see cref="Kin"/> is higher the nearer the file is to the model: most for a file the user opened,
/// then one the game loads for the model, then one whose name is close to the model's.
/// </remarks>
public sealed record FoundAnimations(AnimationEntry Entry, IReadOnlyList<ClipEntry> Clips, IReadOnlyList<float> Fits, int Kin, float Best);

/// <summary>Finds the animations to list for a document.</summary>
/// <remarks>
/// The model's own files come from <see cref="GameAnimations"/>, else by name, and their clips are listed when they move half their bones or any material. Other files are ranked by fit, within the
/// scope. Open and user-added files come first, whole. Text matches clip or file names.
/// </remarks>
public static class AnimationSearch
{
    private const string Suffix = "_Animation";
    private const int Opened = 3, Loaded = 2, Namesake = 2;

    public static IReadOnlyList<FoundAnimations> Find(IEnumerable<AnimationEntry> entries, ModelDocument document, string text = "", ClipScope scope = ClipScope.Used,
        GameAnimations? game = null, Func<string, bool>? opened = null, ClipKind? kind = null)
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

            bool asked = entry.Path.Equals(document.Path, StringComparison.OrdinalIgnoreCase) || opened?.Invoke(entry.Path) == true;
            int near = Kinship(Stem(entry.Path), model);
            bool own = game?.Files.Contains(GameAnimations.NameOf(entry.Path)) == true || (game is not { Actors.Count: > 0 } && near > 0);
            bool Listed(ClipEntry clip)
            {
                if (asked || scope == ClipScope.All) return true;
                float fit = Fitted(clip);
                bool material = clip.Kind.MovesMaterials();
                if (own && (material ? fit > 0f : fit >= SkeletonMatch.Partly)) return true;
                return scope == ClipScope.Fitting && (fit >= SkeletonMatch.Enough || (material && near == Namesake && fit > 0f));
            }

            bool file = Path.GetFileName(entry.Path).Contains(text, StringComparison.OrdinalIgnoreCase);
            List<ClipEntry> clips = [.. entry.Clips.Where(c => (kind is null || c.Kind == kind) && (file || c.Name.Contains(text, StringComparison.OrdinalIgnoreCase)) && Listed(c))];
            if (clips.Count == 0) continue;
            float[] fits = [.. clips.Select(Fitted)];
            found.Add(new FoundAnimations(entry, clips, fits, asked ? Opened : own ? Loaded : Math.Min(near, 1), fits.Max()));
        }

        return [.. found.OrderByDescending(f => f.Kin).ThenByDescending(f => f.Best).ThenBy(f => Path.GetFileName(f.Entry.Path), StringComparer.OrdinalIgnoreCase)];
    }

    private static string Stem(string path)
    {
        string stem = GameAnimations.NameOf(path);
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
