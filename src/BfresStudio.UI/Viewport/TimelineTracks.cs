using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The lines of a timeline under its ruler: each line's name, then its keys or the values it holds, with the playhead across them.</summary>
/// <remarks>
/// A click or drag on the lines moves the playhead as one on the ruler does, and pointing at a held value says which frames it covers. The lines scroll when there are more than fit, and only those in
/// sight are drawn, since a skeleton can have hundreds. What a longer clip layered over the timeline's does past the timeline's end is left out.
/// </remarks>
internal static class TimelineTracks
{
    public const float RowHeight = 20f;

    // The room a key's mark needs from the one before it to be told apart, and half its width.
    private const float MarkRoom = 3f, MarkSize = 3.5f;

    // The names are drawn in the room from the lines' left edge to namesRight; the scale places everything right of it.
    public static void Draw(Playback playback, IReadOnlyList<TimelineRow> rows, Rect rect, float namesRight, TimelineScale scale)
    {
        ImGui.SetCursorScreenPos(rect.Min);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.BeginChild("##tracks", rect.Size);
        float top = ImGui.GetCursorScreenPos().Y, total = rows.Count * RowHeight;
        ImGui.SetCursorScreenPos(new Vector2(namesRight, top));
        ImGui.InvisibleButton("##seek", new Vector2(scale.Left + scale.Width - namesRight + MarkSize * 2f, Math.Max(total, rect.Height)));
        if (ImGui.IsItemActive()) playback.Seek(scale.FrameAt(ImGui.GetIO().MousePos.X));
        bool pointed = ImGui.IsItemHovered();
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        int first = Math.Max(0, (int)(ImGui.GetScrollY() / RowHeight)), end = Math.Min(rows.Count, first + (int)(rect.Height / RowHeight) + 2);
        for (int i = first; i < end; i++) Line(draw, rows[i], new Rect(rect.X, top + i * RowHeight, namesRight - rect.X, RowHeight), scale);
        float head = scale.X(playback.Frame);
        draw.AddLine(new Vector2(head, rect.Y), new Vector2(head, rect.Y + rect.Height), ImGui.GetColorU32(Theme.AccentHover), 2f);
        if (pointed) Pointed(rows, top, scale);
        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    private static void Line(ImDrawListPtr draw, TimelineRow row, Rect name, TimelineScale scale)
    {
        float textTop = name.Y + (RowHeight - ImGui.GetTextLineHeight()) / 2f;
        Vector4 color = row.Heading ? Theme.TextBright : Theme.Text;
        string label = Props.Elide(row.Label, row.Heading ? scale.Left + scale.Width - name.X : name.Width - 8f);
        draw.AddText(new Vector2(name.X, textTop), ImGui.GetColorU32(color), label);
        if (row.Heading) return;
        Vector2 from = new(scale.Left, name.Y + 1f), to = new(scale.Left + scale.Width, name.Y + RowHeight - 1f);
        draw.AddRectFilled(from, to, ImGui.GetColorU32(Theme.Field), 2f);
        for (int i = 0; i < row.Spans.Count && row.Spans[i].Start < scale.Length; i++)
            Span(draw, row.Spans[i], i % 2 == 0 ? Theme.Button : Theme.ButtonHover, new Vector2(textTop, from.Y), scale);
        Marks(draw, row.Keys, name.Y + RowHeight / 2f, scale);
    }

    // Neighbouring stretches take two colours by turns so that they can be told apart. tops holds where the text and the box start.
    private static void Span(ImDrawListPtr draw, TimelineSpan span, Vector4 color, Vector2 tops, TimelineScale scale)
    {
        float left = scale.X(span.Start), right = Math.Max(scale.X(span.End) - 1f, left + 1f);
        draw.AddRectFilled(new Vector2(left, tops.Y), new Vector2(right, tops.Y + RowHeight - 2f), ImGui.GetColorU32(color), 2f);
        if (right - left < 24f) return;
        draw.AddText(new Vector2(left + 4f, tops.X), ImGui.GetColorU32(Theme.Text), Props.Elide(span.Text, right - left - 8f));
    }

    private static void Marks(ImDrawListPtr draw, IReadOnlyList<float> keys, float middle, TimelineScale scale)
    {
        uint color = ImGui.GetColorU32(Theme.KeyMark);
        float drawn = float.MinValue;
        foreach (float key in keys.TakeWhile(k => k <= scale.Length))
        {
            float x = scale.X(key);
            if (x - drawn < MarkRoom) continue;
            drawn = x;
            draw.AddQuadFilled(new Vector2(x, middle - MarkSize), new Vector2(x + MarkSize, middle), new Vector2(x, middle + MarkSize), new Vector2(x - MarkSize, middle), color);
        }
    }

    private static void Pointed(IReadOnlyList<TimelineRow> rows, float top, TimelineScale scale)
    {
        Vector2 mouse = ImGui.GetIO().MousePos;
        int at = (int)((mouse.Y - top) / RowHeight);
        if (at < 0 || at >= rows.Count) return;
        float frame = (mouse.X - scale.Left) / scale.PerFrame;
        if (rows[at].Spans.FirstOrDefault(s => frame >= s.Start && frame < s.End) is not { } span) return;
        int first = (int)span.Start, last = Math.Max(first, (int)MathF.Ceiling(span.End) - 1);
        Tooltip.Show($"{span.Text}\n{(first == last ? $"Frame {first}" : $"Frames {first} to {last}")}");
    }
}
