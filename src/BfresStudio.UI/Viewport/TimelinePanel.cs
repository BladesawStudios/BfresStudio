using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The area under the viewport while a clip is loaded: the transport buttons, the looping and speed, the frame, and the <see cref="Scrubber"/>.</summary>
/// <remarks>It edits the playback in the state, and shows the frames of the clip the timeline runs by. The tooltips name the keys that do the same.</remarks>
public sealed class TimelinePanel(StudioState state)
{
    private const float ButtonWidth = 28f, SpeedWidth = 70f;

    private readonly Scrubber _scrubber = new();

    public void Draw(Rect rect)
    {
        Playback playback = state.Animations.Playback;
        if (playback.Clip is not { } clip) return;
        Area.Begin("Timeline", rect, Theme.Area);
        Header(playback, clip, rect.Width);
        // Closing the clip from the header leaves nothing to scrub.
        if (playback.Clip is not null)
        {
            Vector2 origin = ImGui.GetWindowPos() + new Vector2(8f, Theme.HeaderHeight + 6f);
            _scrubber.Draw(playback, clip, new Rect(origin.X, origin.Y, rect.Width - 16f, rect.Height - Theme.HeaderHeight - 12f));
        }

        Area.End();
    }

    private void Header(Playback playback, AnimationClip clip, float width)
    {
        Area.BeginHeader();
        if (Button("back", "Previous frame (Left)", false, (d, c, color) => Icons.Step(d, c, -1, color))) playback.Step(-1);
        ImGui.SameLine();
        if (Button("play", playback.Playing ? "Pause (Space)" : "Play (Space)", false, (d, c, color) => Icons.PlayPause(d, c, playback.Playing, color))) playback.Toggle();
        ImGui.SameLine();
        if (Button("next", "Next frame (Right)", false, (d, c, color) => Icons.Step(d, c, 1, color))) playback.Step(1);
        ImGui.SameLine(0, 10f);
        if (Button("loop", playback.Loop ? "Looping" : "Playing once", playback.Loop, Icons.Loop)) playback.Loop = !playback.Loop;
        ImGui.SameLine(0, 10f);
        float speed = playback.Speed;
        ImGui.SetNextItemWidth(SpeedWidth);
        if (ImGui.DragFloat("##speed", ref speed, 0.01f, 0.05f, 4f, "%.2fx", ImGuiSliderFlags.AlwaysClamp)) playback.Speed = speed;
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Playback speed: drag, or double-click to type");
        ImGui.SameLine(0, 12f);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted($"{playback.Frame:0.0} / {clip.FrameCount}");
        ImGui.SameLine(0, 14f);
        float room = width - ImGui.GetCursorPosX() - ButtonWidth - 16f;
        string others = playback.Layers.Count > 1 ? $"  (+{playback.Layers.Count - 1})" : "";
        if (room > 40f) ImGui.TextColored(Theme.TextDim, Props.Elide(clip.Name + others, room));
        ImGui.SameLine(width - ButtonWidth - 6f);
        if (Button("close", "Stop all animations", false, Icons.Cross)) state.Animations.Close();
        Area.EndHeader();
    }

    private static bool Button(string id, string tip, bool on, Action<ImDrawListPtr, Vector2, uint> icon)
    {
        Vector2 min = ImGui.GetCursorScreenPos(), size = new(ButtonWidth, ImGui.GetFrameHeight());
        bool clicked = ImGui.InvisibleButton("##" + id, size), hot = ImGui.IsItemHovered();
        if (hot) Tooltip.Show(tip);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, min + size, ImGui.GetColorU32(on ? Theme.Accent : hot ? Theme.ButtonHover : Theme.Button), Theme.WidgetRounding);
        icon(draw, min + size / 2f, ImGui.GetColorU32(on ? Theme.TextBright : Theme.Text));
        return clicked;
    }
}
