namespace BfresStudio;

/// <summary>Short names for a set of files, which tell apart those of one file name.</summary>
/// <remarks>
/// A file whose name no other has goes by its name. Files that share one have before it, in brackets, the nearest folder up their paths from where they are no longer alike, as a game's file and a mod's copy of
/// it do.
/// </remarks>
public static class FileLabels
{
    public static IReadOnlyDictionary<string, string> For(IEnumerable<string> paths)
    {
        Dictionary<string, string> labels = new(StringComparer.OrdinalIgnoreCase);
        foreach (IGrouping<string, string> named in paths.Distinct(StringComparer.OrdinalIgnoreCase).GroupBy(p => Parts(p).LastOrDefault() ?? "", StringComparer.OrdinalIgnoreCase))
        {
            string[] same = [.. named];
            // Each path's folders, the nearest first.
            string[][] folders = [.. same.Select(p => Parts(p).SkipLast(1).Reverse().ToArray())];
            int alike = 0;
            while (same.Length > 1 && folders.All(f => alike < f.Length && f[alike].Equals(folders[0][alike], StringComparison.OrdinalIgnoreCase))) alike++;
            for (int i = 0; i < same.Length; i++)
                labels[same[i]] = same.Length > 1 && alike < folders[i].Length ? $"[{folders[i][alike]}] {named.Key}" : named.Key;
        }

        return labels;
    }

    // Both separators divide a path on every system: one kept from a file written on Windows is read on Linux too.
    private static string[] Parts(string path) => path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
}
