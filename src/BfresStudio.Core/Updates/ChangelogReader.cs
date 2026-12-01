namespace BfresStudio;

/// <summary>Reads one version's part out of CHANGELOG.md.</summary>
/// <remarks>A version's part is what stands under its "## [1.2.0]" heading, up to the next heading of that kind. The heading may carry a leading "v" and words after the bracket.</remarks>
public static class ChangelogReader
{
    private const string Opening = "## [";

    // The text without its heading, or null when the version has none.
    public static string? Section(string changelog, Version version)
    {
        string[] lines = changelog.Replace("\r\n", "\n").Split('\n');
        int heading = Array.FindIndex(lines, line => Names(line, version));
        if (heading < 0) return null;
        int next = Array.FindIndex(lines, heading + 1, line => line.StartsWith(Opening, StringComparison.Ordinal));
        string section = string.Join('\n', lines[(heading + 1)..(next < 0 ? lines.Length : next)]).Trim();
        return section.Length == 0 ? null : section;
    }

    private static bool Names(string line, Version version)
    {
        if (!line.StartsWith(Opening, StringComparison.Ordinal)) return false;
        int close = line.IndexOf(']');
        return close > 0 && AppVersion.TryParse(line[Opening.Length..close], out Version named) && named == version;
    }
}
