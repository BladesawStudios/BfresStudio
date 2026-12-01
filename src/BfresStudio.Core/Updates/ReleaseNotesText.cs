using System.Text.RegularExpressions;

namespace BfresStudio;

/// <summary>Turns notes written in Markdown into the plain text the studio shows.</summary>
/// <remarks>Pictures and HTML tags are dropped, a link keeps its words, and the marks of headings, emphasis and code go. Underscores inside a word stay, as names of files and settings have them.</remarks>
public static partial class ReleaseNotesText
{
    public static string ToPlain(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return "";
        string text = markdown.Replace("\r\n", "\n");
        text = Pictures().Replace(text, "");
        text = Links().Replace(text, "$1");
        text = Tags().Replace(text, "");
        text = Headings().Replace(text, "");
        text = Stars().Replace(text, "$2");
        text = Underscores().Replace(text, "$2");
        text = text.Replace("`", "");
        return BlankRuns().Replace(text, "\n\n").Trim();
    }

    [GeneratedRegex(@"!\[[^\]]*\]\([^)]*\)")]
    private static partial Regex Pictures();

    [GeneratedRegex(@"\[([^\]]+)\]\([^)]*\)")]
    private static partial Regex Links();

    [GeneratedRegex(@"</?[a-zA-Z][^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"^[ \t]{0,3}#{1,6}[ \t]*", RegexOptions.Multiline)]
    private static partial Regex Headings();

    [GeneratedRegex(@"(\*\*|\*)(?=\S)(.+?)(?<=\S)\1")]
    private static partial Regex Stars();

    [GeneratedRegex(@"(?<!\w)(__|_)(?=\S)(.+?)(?<=\S)\1(?!\w)")]
    private static partial Regex Underscores();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankRuns();
}
