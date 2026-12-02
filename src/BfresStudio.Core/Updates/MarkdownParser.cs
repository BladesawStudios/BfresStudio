using System.Text;
using System.Text.RegularExpressions;

namespace BfresStudio;

public enum BlockKind { Paragraph, Heading, Bullet, Quote, Code, Rule }

[Flags]
public enum SpanStyle { None = 0, Bold = 1, Italic = 2, Code = 4, Link = 8 }

/// <summary>A run of text that is all in one style, and where it goes if it is a link.</summary>
public sealed record MarkdownSpan(string Text, SpanStyle Style, string? Url = null);

/// <summary>One block of a Markdown text.</summary>
/// <remarks>Level is a heading's depth (1 to 6) or a list item's indent (0 to 4). Marker is a list item's bullet or number. A code block holds its lines as they were written, and the others their text as spans.</remarks>
public sealed record MarkdownBlock(BlockKind Kind, int Level, string Marker, IReadOnlyList<MarkdownSpan> Spans, IReadOnlyList<string> Lines);

/// <summary>Reads the Markdown the release notes are written in: headings, paragraphs, lists, quotes, code, rules, and bold, italic, code and links inside the text.</summary>
/// <remarks>
/// It is meant for notes, not for every document: tables and nested quotes are left as text. Pictures, HTML tags and comments are dropped, so notes written for GitHub's page show their words and nothing else.
/// A line that goes on after a list item or a paragraph joins it, and a blank line ends it.
/// </remarks>
public static partial class MarkdownParser
{
    public static IReadOnlyList<MarkdownBlock> Parse(string? markdown)
    {
        List<MarkdownBlock> blocks = [];
        if (string.IsNullOrWhiteSpace(markdown)) return blocks;
        string text = Comments().Replace(markdown.Replace("\r\n", "\n"), "");
        text = Tags().Replace(text, "");
        string[] lines = text.Split('\n');
        StringBuilder? open = null;
        BlockKind openKind = BlockKind.Paragraph;
        int level = 0;
        string marker = "";
        bool quotedTitle = false;

        void Flush()
        {
            if (open is { Length: > 0 } && Inline(open.ToString().Trim()) is { Count: > 0 } spans && !spans.All(s => string.IsNullOrWhiteSpace(s.Text))) blocks.Add(new MarkdownBlock(openKind, level, marker, spans, []));
            open = null;
        }

        void Begin(BlockKind kind, int depth, string mark, string first)
        {
            Flush();
            (openKind, level, marker) = (kind, depth, mark);
            open = new StringBuilder(first);
        }

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd(), trimmed = line.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                Flush();
                List<string> code = [];
                for (i++; i < lines.Length && !lines[i].Trim().StartsWith("```", StringComparison.Ordinal); i++) code.Add(lines[i].TrimEnd());
                blocks.Add(new MarkdownBlock(BlockKind.Code, 0, "", [], code));
                continue;
            }

            if (trimmed.Length == 0)
            {
                Flush();
                continue;
            }

            if (Heading().Match(line) is { Success: true } heading)
            {
                Flush();
                blocks.Add(new MarkdownBlock(BlockKind.Heading, heading.Groups[1].Length, "", Inline(heading.Groups[2].Value.Trim()), []));
                continue;
            }

            if (Rule().IsMatch(line))
            {
                Flush();
                blocks.Add(new MarkdownBlock(BlockKind.Rule, 0, "", [], []));
                continue;
            }

            if (trimmed.StartsWith('>'))
            {
                // A heading inside a quote is its own bold line.
                string quoted = trimmed[1..].TrimStart();
                bool title = quoted.StartsWith('#');
                if (title) quoted = "**" + quoted.TrimStart('#', ' ') + "**";
                if (open is null || openKind != BlockKind.Quote || quoted.Length == 0 || title || quotedTitle) Begin(BlockKind.Quote, 0, "", quoted);
                else open.Append(' ').Append(quoted);
                quotedTitle = title;
                continue;
            }

            if (Item().Match(line) is { Success: true } item)
            {
                string mark = item.Groups[2].Value;
                Begin(BlockKind.Bullet, Math.Min(item.Groups[1].Length / 2, 4), char.IsDigit(mark[0]) ? mark : "•", item.Groups[3].Value);
                continue;
            }

            // Goes on after the item or paragraph above it, if there is one.
            if (open is not null && (openKind != BlockKind.Bullet || line.Length > line.TrimStart().Length) && openKind != BlockKind.Quote) open.Append(' ').Append(trimmed);
            else Begin(BlockKind.Paragraph, 0, "", trimmed);
        }

        Flush();
        return blocks;
    }

    // Splits text into runs of one style each. Marks that have no partner stay as written.
    public static IReadOnlyList<MarkdownSpan> Inline(string text)
    {
        List<MarkdownSpan> spans = [];
        Inline(text, SpanStyle.None, null, spans);
        return spans;
    }

    private static void Inline(string s, SpanStyle style, string? url, List<MarkdownSpan> output)
    {
        StringBuilder plain = new();

        void Flush()
        {
            if (plain.Length == 0) return;
            output.Add(new MarkdownSpan(plain.ToString(), style, url));
            plain.Clear();
        }

        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\' && i + 1 < s.Length && char.IsPunctuation(s[i + 1]))
            {
                plain.Append(s[++i]);
                continue;
            }

            if (c == '`' && s.IndexOf('`', i + 1) is var end and > 0)
            {
                Flush();
                output.Add(new MarkdownSpan(s[(i + 1)..end], style | SpanStyle.Code, url));
                i = end;
                continue;
            }

            if (c == '!' && Picture().Match(s, i) is { Success: true, Index: var at } picture && at == i)
            {
                Flush();
                i += picture.Length - 1;
                continue;
            }

            if (c == '[' && Link().Match(s, i) is { Success: true, Index: var start } link && start == i)
            {
                Flush();
                Inline(link.Groups[1].Value, style | SpanStyle.Link, link.Groups[2].Value, output);
                i += link.Length - 1;
                continue;
            }

            if ((c == '*' || c == '_') && Emphasis(s, i, c) is { } found)
            {
                Flush();
                Inline(s[(i + found.Marker)..found.Close], style | (found.Marker == 2 ? SpanStyle.Bold : SpanStyle.Italic), url, output);
                i = found.Close + found.Marker - 1;
                continue;
            }

            plain.Append(c);
        }

        Flush();
    }

    // The closing mark of an emphasis that opens at i, if it has one. An underscore in the middle of a word is no mark.
    private static (int Marker, int Close)? Emphasis(string s, int i, char c)
    {
        int marker = i + 1 < s.Length && s[i + 1] == c ? 2 : 1;
        if (c == '_' && i > 0 && char.IsLetterOrDigit(s[i - 1])) return null;
        int first = i + marker;
        if (first >= s.Length || char.IsWhiteSpace(s[first])) return null;
        string mark = new(c, marker);
        for (int close = s.IndexOf(mark, first + 1, StringComparison.Ordinal); close > 0; close = s.IndexOf(mark, close + 1, StringComparison.Ordinal))
        {
            if (char.IsWhiteSpace(s[close - 1])) continue;
            int after = close + marker;
            if (c == '_' && after < s.Length && char.IsLetterOrDigit(s[after])) continue;
            return (marker, close);
        }

        return null;
    }

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"</?[a-zA-Z][^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"^\s{0,3}(#{1,6})\s+(.*?)\s*#*\s*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^\s{0,3}([-*_])(\s*\1){2,}\s*$")]
    private static partial Regex Rule();

    [GeneratedRegex(@"^(\s*)([-*+]|\d+[.)])\s+(.*)$")]
    private static partial Regex Item();

    [GeneratedRegex(@"!\[[^\]]*\]\([^)]*\)")]
    private static partial Regex Picture();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]*)[^)]*\)")]
    private static partial Regex Link();
}
