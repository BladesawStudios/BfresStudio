using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The ruler of a timeline: numbered ticks, a mark at every frame something is keyed at, and the playhead, which a click or drag moves.</summary>
/// <remarks>Dragging goes to whole frames and stops playing. Marks closer together than they can be told apart are drawn once.</remarks>
internal sealed class Scrubber
{
    // How far in from the ruler's ends the timeline's first and last frames stand.
    public const float Edge = 14f;

    // The least room between two numbered ticks.
    private const float TickRoom = 48f, MarkHeight = 7f;

    private AnimationClip? _keyedFor;
    private IReadOnlyList<float> _keys = [];

    public void Draw(Playback playback, AnimationClip clip, Rect rect, TimelineScale scale)
    {
        if (!ReferenceEquals(_keyedFor, clip)) (_keyedFor, _keys) = (clip, clip.KeyFrames);
        ImGui.SetCursorScreenPos(rect.Min);
        ImGui.InvisibleButton("##scrub", rect.Size);
        if (ImGui.IsItemActive()) playback.Seek(scale.FrameAt(ImGui.GetIO().MousePos.X));
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(rect.Min, rect.Min + rect.Size, ImGui.GetColorU32(Theme.Field), Theme.WidgetRounding);
        float head = scale.X(playback.Frame);
        Ticks(draw, rect, scale, head);
        float bottom = rect.Y + rect.Height - 3f, drawn = float.MinValue;
        uint mark = ImGui.GetColorU32(Theme.KeyMark);
        foreach (float key in _keys)
        {
            float x = scale.X(key);
            if (x - drawn < 2f) continue;
            drawn = x;
            draw.AddLine(new Vector2(x, bottom - MarkHeight), new Vector2(x, bottom), mark);
        }

        Playhead(draw, rect, head, scale.Number(playback.Frame));
    }

    private static void Ticks(ImDrawListPtr draw, Rect rect, TimelineScale scale, float head)
    {
        // The first of 1, 2, 5, 10, 20, 50, ... frames that leaves the numbers room.
        int step = 1;
        for (int i = 0; step * scale.PerFrame < TickRoom && step < scale.Last; i++) step = i % 3 == 1 ? step / 2 * 5 : step * 2;
        uint line = ImGui.GetColorU32(Theme.Separator), text = ImGui.GetColorU32(Theme.TextDim);
        for (int frame = 0; frame <= scale.Last; frame += step)
        {
            float x = scale.X(frame);
            draw.AddLine(new Vector2(x, rect.Y + 16f), new Vector2(x, rect.Y + rect.Height - 3f), line);
            string label = frame.ToString();
            float half = ImGui.CalcTextSize(label).X / 2f;
            // A number the playhead's own label would run into is left out.
            if (MathF.Abs(x - head) > half * 2f + 8f) draw.AddText(new Vector2(x - half, rect.Y + 1f), text, label);
        }
    }

    private static void Playhead(ImDrawListPtr draw, Rect rect, float x, int frame)
    {
        uint accent = ImGui.GetColorU32(Theme.AccentHover);
        string label = frame.ToString();
        Vector2 text = ImGui.CalcTextSize(label), half = new(text.X / 2f + 5f, 0f);
        draw.AddLine(new Vector2(x, rect.Y + 2f), new Vector2(x, rect.Y + rect.Height), accent, 2f);
        draw.AddRectFilled(new Vector2(x, rect.Y) - half, new Vector2(x, rect.Y + text.Y + 2f) + half, accent, Theme.WidgetRounding);
        draw.AddText(new Vector2(x - text.X / 2f, rect.Y + 1f), ImGui.GetColorU32(Theme.TextBright), label);
    }
}
