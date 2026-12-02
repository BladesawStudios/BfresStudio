using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Draws Markdown the way the release notes are written: headings, paragraphs, lists, quotes, code and rules, with bold, italic, code and links inside the text.</summary>
/// <remarks>
/// The interface has one weight of one typeface, so bold is that face drawn twice a hair apart and brighter, italic is dimmer, and code sits on a darker chip. Text wraps by word. A link opens through the
/// callback it is given, and the pointer shows it can. <see cref="Height"/> lays the text out without drawing it, which is how a box knows how tall to be.
/// </remarks>
internal static class MarkdownView
{
    private const float Indent = 18f, BlockGap = 7f, ItemGap = 3f;

    public static float Height(IReadOnlyList<MarkdownBlock> blocks, float width) => Run(blocks, width, null, false);

    // Draws from the cursor, takes the room the text needs and returns its height.
    public static float Draw(IReadOnlyList<MarkdownBlock> blocks, float width, Action<string> open)
    {
        float height = Run(blocks, width, open, true);
        ImGui.Dummy(new Vector2(width, height));
        return height;
    }

    private static float Run(IReadOnlyList<MarkdownBlock> blocks, float width, Action<string>? open, bool draw)
    {
        Vector2 origin = draw ? ImGui.GetCursorScreenPos() : Vector2.Zero;
        ImDrawListPtr list = draw ? ImGui.GetWindowDrawList() : default;
        float y = 0f;
        BlockKind? before = null;
        foreach (MarkdownBlock block in blocks)
        {
            if (before is { } previous) y += previous == BlockKind.Bullet && block.Kind == BlockKind.Bullet ? ItemGap : BlockGap;
            before = block.Kind;
            y = Block(block, origin, list, y, width, open, draw);
        }

        return y;
    }

    private static float Block(MarkdownBlock block, Vector2 origin, ImDrawListPtr list, float y, float width, Action<string>? open, bool draw)
    {
        switch (block.Kind)
        {
            case BlockKind.Heading:
            {
                float scale = block.Level == 1 ? 1.35f : block.Level == 2 ? 1.2f : 1.05f;
                y = Flow(block.Spans, origin, list, 0f, y, width, scale, Theme.TextBright, true, open, draw);
                if (block.Level <= 2 && draw) list.AddLine(origin + new Vector2(0, y + 2f), origin + new Vector2(width, y + 2f), ImGui.GetColorU32(Theme.Separator));
                return block.Level <= 2 ? y + 4f : y;
            }

            case BlockKind.Bullet:
            {
                float x = block.Level * Indent;
                // The typeface has no bullet character, so a bullet is drawn.
                if (draw && block.Marker == "•") list.AddCircleFilled(origin + new Vector2(x + 6f, y + ImGui.GetTextLineHeight() / 2f + 1f), 2.5f, ImGui.GetColorU32(Theme.TextDim));
                else if (draw) list.AddText(origin + new Vector2(x + 2f, y), ImGui.GetColorU32(Theme.TextDim), block.Marker);
                return Flow(block.Spans, origin, list, x + Indent, y, width, 1f, Theme.Text, false, open, draw);
            }

            case BlockKind.Quote:
            {
                float top = y;
                y = Flow(block.Spans, origin, list, 12f, y, width, 1f, Theme.TextDim, false, open, draw);
                if (draw) list.AddRectFilled(origin + new Vector2(0, top), origin + new Vector2(3f, y), ImGui.GetColorU32(Theme.Accent));
                return y;
            }

            case BlockKind.Code:
            {
                float line = ImGui.GetTextLineHeight(), pad = 6f, height = block.Lines.Count * line + pad * 2f;
                if (draw)
                {
                    list.AddRectFilled(origin + new Vector2(0, y), origin + new Vector2(width, y + height), ImGui.GetColorU32(Theme.Gap), Theme.WidgetRounding);
                    for (int i = 0; i < block.Lines.Count; i++) list.AddText(origin + new Vector2(pad, y + pad + i * line), ImGui.GetColorU32(Theme.Text), block.Lines[i]);
                }

                return y + height;
            }

            case BlockKind.Rule:
                if (draw) list.AddLine(origin + new Vector2(0, y + 4f), origin + new Vector2(width, y + 4f), ImGui.GetColorU32(Theme.Outline));
                return y + 8f;

            default:
                return Flow(block.Spans, origin, list, 0f, y, width, 1f, Theme.Text, false, open, draw);
        }
    }

    // Lays words out from x to the right edge, and returns the y below the last line.
    private static float Flow(IReadOnlyList<MarkdownSpan> spans, Vector2 origin, ImDrawListPtr list, float left, float y, float width, float scale, Vector4 color, bool bold, Action<string>? open, bool draw)
    {
        ImFontPtr font = ImGui.GetFont();
        float size = ImGui.GetFontSize() * scale, line = ImGui.GetTextLineHeight() * scale + 2f;
        float space = font.CalcTextSizeA(size, float.MaxValue, 0f, " ").X, x = 0f, room = Math.Max(width - left, 40f);
        bool pending = false, any = false;
        foreach (MarkdownSpan span in spans)
        {
            for (int i = 0; i < span.Text.Length;)
            {
                if (char.IsWhiteSpace(span.Text[i]))
                {
                    pending = true;
                    i++;
                    continue;
                }

                int end = i;
                while (end < span.Text.Length && !char.IsWhiteSpace(span.Text[end])) end++;
                string word = span.Text[i..end];
                i = end;
                float w = font.CalcTextSizeA(size, float.MaxValue, 0f, word).X, gap = pending && x > 0f ? space : 0f;
                pending = false;
                if (x > 0f && x + gap + w > room)
                {
                    x = 0f;
                    y += line;
                    gap = 0f;
                }

                x += gap;
                any = true;
                if (draw) Word(font, size, origin + new Vector2(left + x, y), w, line, word, span, color, bold, open);
                x += w;
            }

            if (span.Text.Length > 0 && char.IsWhiteSpace(span.Text[^1])) pending = true;
        }

        return any ? y + line : y;
    }

    private static void Word(ImFontPtr font, float size, Vector2 at, float width, float line, string word, MarkdownSpan span, Vector4 color, bool bold, Action<string>? open)
    {
        ImDrawListPtr list = ImGui.GetWindowDrawList();
        Vector2 min = at, max = at + new Vector2(width, line);
        bool link = span.Style.HasFlag(SpanStyle.Link) && span.Url is not null;
        bool hot = link && ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(min, max);
        if (span.Style.HasFlag(SpanStyle.Code)) list.AddRectFilled(min - new Vector2(2f, 0f), max + new Vector2(2f, 0f), ImGui.GetColorU32(Theme.Gap), 3f);
        Vector4 shade = link ? (hot ? Theme.AccentHover : Theme.Accent with { X = 0.55f, Y = 0.72f, Z = 0.95f }) : span.Style.HasFlag(SpanStyle.Bold) || bold ? Theme.TextBright : span.Style.HasFlag(SpanStyle.Italic) ? Theme.TextDim : color;
        uint packed = ImGui.GetColorU32(shade);
        list.AddText(font, size, at, packed, word);
        if (bold || span.Style.HasFlag(SpanStyle.Bold)) list.AddText(font, size, at + new Vector2(0.6f, 0f), packed, word);
        if (!link) return;
        list.AddLine(new Vector2(min.X, max.Y - 2f), new Vector2(max.X, max.Y - 2f), packed);
        if (!hot) return;
        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        Tooltip.Show(span.Url!);
        if (open is not null && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) open(span.Url!);
    }
}
