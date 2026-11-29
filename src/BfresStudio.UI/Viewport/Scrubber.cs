using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A clip's frames as a strip: numbered ticks, a mark at every frame something is keyed at, and the playhead, which a click or drag moves.</summary>
/// <remarks>Dragging goes to whole frames and stops playing. Marks closer together than they can be told apart are drawn once.</remarks>
internal sealed class Scrubber
{
    // The least room between two numbered ticks, and how far in from the ends the first and last frames stand.
    private const float TickRoom = 48f, Edge = 14f, MarkHeight = 7f;

    private AnimationClip? _keyedFor;
    private IReadOnlyList<float> _keys = [];

    public void Draw(Playback playback, AnimationClip clip, Rect rect)
    {
        if (!ReferenceEquals(_keyedFor, clip)) (_keyedFor, _keys) = (clip, clip.KeyFrames);
        if (rect.Width <= Edge * 2f || rect.Height <= MarkHeight) return;
        float end = Math.Max(clip.FrameCount, 1), left = rect.X + Edge, span = rect.Width - Edge * 2f;
        ImGui.SetCursorScreenPos(rect.Min);
        ImGui.InvisibleButton("##scrub", rect.Size);
        if (ImGui.IsItemActive()) playback.Seek(MathF.Round((ImGui.GetIO().MousePos.X - left) / span * end));
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(rect.Min, rect.Min + rect.Size, ImGui.GetColorU32(Theme.Field), Theme.WidgetRounding);
        float head = left + playback.Frame / end * span;
        Ticks(draw, rect, left, span, end, head);
        float bottom = rect.Y + rect.Height - 3f, drawn = float.MinValue;
        uint mark = ImGui.GetColorU32(Theme.KeyMark);
        foreach (float key in _keys)
        {
            float x = left + Math.Clamp(key / end, 0f, 1f) * span;
            if (x - drawn < 2f) continue;
            drawn = x;
            draw.AddLine(new Vector2(x, bottom - MarkHeight), new Vector2(x, bottom), mark);
        }

        Playhead(draw, rect, head, playback.Frame);
    }

    private static void Ticks(ImDrawListPtr draw, Rect rect, float left, float span, float end, float head)
    {
        // The first of 1, 2, 5, 10, 20, 50, ... frames that leaves the numbers room.
        int step = 1;
        for (int i = 0; step / end * span < TickRoom && step < end; i++) step = i % 3 == 1 ? step / 2 * 5 : step * 2;
        uint line = ImGui.GetColorU32(Theme.Separator), text = ImGui.GetColorU32(Theme.TextDim);
        for (int frame = 0; frame <= end; frame += step)
        {
            float x = left + frame / end * span;
            draw.AddLine(new Vector2(x, rect.Y + 16f), new Vector2(x, rect.Y + rect.Height - 3f), line);
            string label = frame.ToString();
            float half = ImGui.CalcTextSize(label).X / 2f;
            // A number the playhead's own label would run into is left out.
            if (MathF.Abs(x - head) > half * 2f + 8f) draw.AddText(new Vector2(x - half, rect.Y + 1f), text, label);
        }
    }

    private static void Playhead(ImDrawListPtr draw, Rect rect, float x, float frame)
    {
        uint accent = ImGui.GetColorU32(Theme.AccentHover);
        string label = MathF.Round(frame).ToString("0");
        Vector2 text = ImGui.CalcTextSize(label), half = new(text.X / 2f + 5f, 0f);
        draw.AddLine(new Vector2(x, rect.Y + 2f), new Vector2(x, rect.Y + rect.Height), accent, 2f);
        draw.AddRectFilled(new Vector2(x, rect.Y) - half, new Vector2(x, rect.Y + text.Y + 2f) + half, accent, Theme.WidgetRounding);
        draw.AddText(new Vector2(x - text.X / 2f, rect.Y + 1f), ImGui.GetColorU32(Theme.TextBright), label);
    }
}
