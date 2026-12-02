namespace BfresStudio.Core.Tests;

public sealed class MarkdownParserTests
{
    private static string Words(MarkdownBlock block) => string.Concat(block.Spans.Select(s => s.Text)).Trim();

    [Fact]
    public void HeadingsParagraphsAndListsAreBlocksOfTheirOwn()
    {
        IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse("# Title\n\nOne line\nand another.\n\n- first\n- second\n  carries on\n  - nested\n1. numbered\n");
        Assert.Equal([BlockKind.Heading, BlockKind.Paragraph, BlockKind.Bullet, BlockKind.Bullet, BlockKind.Bullet, BlockKind.Bullet], blocks.Select(b => b.Kind));
        Assert.Equal(1, blocks[0].Level);
        Assert.Equal("One line and another.", Words(blocks[1]));
        Assert.Equal("second carries on", Words(blocks[3]));
        Assert.Equal(1, blocks[4].Level);
        Assert.Equal(("•", "1."), (blocks[2].Marker, blocks[5].Marker));
    }

    [Fact]
    public void EmphasisCodeAndLinksBecomeStyledRuns()
    {
        IReadOnlyList<MarkdownSpan> spans = MarkdownParser.Inline("A **bold** and *soft* word, `code_x`, and [a link](https://example.com \"t\").");
        Assert.Equal("A bold and soft word, code_x, and a link.", string.Concat(spans.Select(s => s.Text)));
        Assert.Equal(SpanStyle.Bold, spans.Single(s => s.Text == "bold").Style);
        Assert.Equal(SpanStyle.Italic, spans.Single(s => s.Text == "soft").Style);
        Assert.Equal(SpanStyle.Code, spans.Single(s => s.Text == "code_x").Style);
        MarkdownSpan link = spans.Single(s => s.Style == SpanStyle.Link);
        Assert.Equal(("a link", "https://example.com"), (link.Text, link.Url));
    }

    [Fact]
    public void UnderscoresInsideWordsAndMarksWithoutAPartnerStayAsWritten()
    {
        Assert.Equal("snake_case_name and 2 * 3 and **open", string.Concat(MarkdownParser.Inline("snake_case_name and 2 * 3 and **open").Select(s => s.Text)));
    }

    [Fact]
    public void QuotesCodeAndRulesAreRead()
    {
        IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse("> ## !! ALPHA !!\n> Back up.\n\n```\nlet x = 1;\n  y\n```\n\n---\n");
        Assert.Equal([BlockKind.Quote, BlockKind.Quote, BlockKind.Code, BlockKind.Rule], blocks.Select(b => b.Kind));
        Assert.Equal("!! ALPHA !!", Words(blocks[0]));
        Assert.Equal(SpanStyle.Bold, blocks[0].Spans[0].Style);
        Assert.Equal("Back up.", Words(blocks[1]));
        Assert.Equal(["let x = 1;", "  y"], blocks[2].Lines);
    }

    [Fact]
    public void PicturesTagsAndCommentsAreDropped()
    {
        IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse("<div align=\"center\">\n![shot](a.png)\n<!-- hidden -->\nText <b>here</b>\n</div>");
        Assert.Equal("Text here", Words(Assert.Single(blocks)));
    }

    [Fact]
    public void NothingGivesNoBlocks()
    {
        Assert.Empty(MarkdownParser.Parse(null));
        Assert.Empty(MarkdownParser.Parse("  \n\n"));
    }
}
