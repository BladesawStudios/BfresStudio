using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Divides the window into the top bar, the status bar and, between them, the outliner, the viewport and the properties editor, with a draggable gap between the areas.</summary>
/// <remarks>
/// The side widths are the only layout state; the viewport takes whatever is left. <see cref="Place"/> returns the rectangles for the window size and moves a width when its gap is
/// dragged, with the cursor changing over a gap. Widths are clamped so no area collapses and the viewport keeps a usable size on a small window.
/// </remarks>
public sealed class ShellLayout
{
    private const float MinSide = 180f, MaxSide = 520f, MinViewport = 320f, Hit = 6f;

    private float _left = 230f, _right = 320f;

    public Rect TopBar { get; private set; }

    public Rect StatusBar { get; private set; }

    public Rect Left { get; private set; }

    public Rect Viewport { get; private set; }

    public Rect Right { get; private set; }

    public void Place(Vector2 window)
    {
        float gap = Theme.GapSize, top = Theme.TopBarHeight, bottom = window.Y - Theme.StatusHeight;
        float height = bottom - top - gap, available = window.X - gap * 4f;
        _left = Math.Clamp(_left, MinSide, MaxSide);
        _right = Math.Clamp(_right, MinSide, MaxSide);
        float overflow = _left + _right + MinViewport - available;
        if (overflow > 0f)
        {
            _left = Math.Max(MinSide, _left - overflow / 2f);
            _right = Math.Max(MinSide, _right - overflow / 2f);
        }

        float viewport = Math.Max(available - _left - _right, 1f);
        TopBar = new Rect(0, 0, window.X, top);
        StatusBar = new Rect(0, bottom, window.X, Theme.StatusHeight);
        Left = new Rect(gap, top, _left, height);
        Viewport = new Rect(gap * 2f + _left, top, viewport, height);
        Right = new Rect(gap * 3f + _left + viewport, top, _right, height);
        Drag(Left, ref _left, 1f);
        Drag(Right, ref _right, -1f);
    }

    // The gap just outside an area's inner edge is the handle; direction says which way the mouse must move to widen the area.
    private static void Drag(Rect area, ref float width, float direction)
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
        if (ImGui.IsItemActive()) width += ImGui.GetIO().MouseDelta.X * direction;
        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar();
    }
}
