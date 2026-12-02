using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Divides the window into the top bar, the status bar and, between them, the outliner, the viewport (with the timeline under it while there is one) and the properties editor, with a draggable gap between the areas.</summary>
/// <remarks>
/// The side widths are the only layout state; the viewport takes whatever is left. <see cref="Place"/> is given the height the timeline asks for, which it holds under half of the room, returns the
/// rectangles for the window size and moves a width when its gap is dragged, with the cursor changing over a gap. Widths are clamped so no area collapses and the viewport keeps a usable size on a small window.
/// </remarks>
public sealed class ShellLayout
{
    private const float MinSide = 180f, MaxSide = 520f, MinViewport = 320f, Hit = 6f;

    // A small window squeezes the sides without changing these.
    private float _left = 300f, _right = 360f;

    // The widths the user dragged to, kept between runs.
    public float LeftWidth
    {
        get => _left;
        set => _left = value;
    }

    public float RightWidth
    {
        get => _right;
        set => _right = value;
    }

    public Rect TopBar { get; private set; }

    // Above the viewport only; empty without tabs.
    public Rect Tabs { get; private set; }

    public Rect StatusBar { get; private set; }

    public Rect Left { get; private set; }

    public Rect Viewport { get; private set; }

    public Rect Right { get; private set; }

    public Rect Timeline { get; private set; }

    public void Place(Vector2 window, float? timeline, bool tabs = false)
    {
        float gap = Theme.GapSize, top = Theme.TopBarHeight, bottom = window.Y - Theme.StatusHeight;
        float height = bottom - top - gap, available = window.X - gap * 4f;
        _left = Math.Clamp(_left, MinSide, MaxSide);
        _right = Math.Clamp(_right, MinSide, MaxSide);
        float left = _left, right = _right, overflow = left + right + MinViewport - available;
        if (overflow > 0f)
        {
            left = Math.Max(MinSide, left - overflow / 2f);
            right = Math.Max(MinSide, right - overflow / 2f);
        }

        float viewport = Math.Max(available - left - right, 1f);
        TopBar = new Rect(0, 0, window.X, top);
        StatusBar = new Rect(0, bottom, window.X, Theme.StatusHeight);
        Left = new Rect(gap, top, left, height);
        float lines = MathF.Min(timeline ?? 0f, height * 0.45f);
        float strip = tabs ? TabStrip.Height + gap : 0f;
        Tabs = new Rect(gap * 2f + left, top, viewport, TabStrip.Height);
        Viewport = new Rect(gap * 2f + left, top + strip, viewport, height - strip - (timeline is null ? 0f : lines + gap));
        Timeline = new Rect(Viewport.X, top + height - lines, viewport, lines);
        Right = new Rect(gap * 3f + left + viewport, top, right, height);
        // Drag from the current width, so a squeezed side doesn't jump.
        if (Drag(Left, ref left, 1f)) _left = left;
        if (Drag(Right, ref right, -1f)) _right = right;
    }

    // The handle is the gap past the inner edge; direction is the way that widens.
    private static bool Drag(Rect area, ref float width, float direction)
    {
        float edge = direction > 0f ? area.X + area.Width : area.X;
        Rect handle = new(edge - Hit, area.Y, Hit * 2f, area.Height);
        string id = "gap" + (direction > 0f ? "L" : "R");
        ImGui.SetNextWindowPos(handle.Min);
        ImGui.SetNextWindowSize(handle.Size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
        ImGui.Begin(id, ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoBackground);
        ImGui.InvisibleButton("##drag", handle.Size);
        if (ImGui.IsItemHovered() || ImGui.IsItemActive()) ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEW);
        bool moved = ImGui.IsItemActive();
        if (moved) width += ImGui.GetIO().MouseDelta.X * direction;
        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar();
        return moved;
    }
}
