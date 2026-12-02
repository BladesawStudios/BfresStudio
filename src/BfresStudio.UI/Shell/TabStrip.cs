using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The row of tabs under the top bar, one for each open file, drawn once there are two.</summary>
/// <remarks>A click brings a tab forward, the cross or a middle click closes it (asking first if it has changes) and a dot in place of the cross marks unsaved changes. Tabs share the width and narrow when there are many.</remarks>
public sealed class TabStrip(StudioState state)
{
    public const float Height = 28f;
    private const float MaxWidth = 220f, MinWidth = 70f, Gap = 2f, Cross = 14f;

    // Whether there is anything to draw; one file's name is already in the title.
    public static bool Shown(StudioState state) => state.Tabs.All.Count >= 2;

    // Draws into the window that is current, at the origin given.
    public void Draw(Vector2 origin, float width)
    {
        Rect rect = new(origin.X, origin.Y, width, Height);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(rect.Min, rect.Min + rect.Size, ImGui.GetColorU32(Theme.TabIdle));
        draw.AddLine(rect.Min + new Vector2(0, Height), rect.Min + new Vector2(width, Height), ImGui.GetColorU32(Theme.Separator));
        IReadOnlyList<FileTab> tabs = state.Tabs.All;
        float each = Math.Clamp((rect.Width - Theme.GapSize * 2f - Gap * (tabs.Count - 1)) / tabs.Count, MinWidth, MaxWidth);
        FileTab? close = null;
        for (int i = 0; i < tabs.Count; i++)
        {
            Vector2 min = rect.Min + new Vector2(Theme.GapSize + i * (each + Gap), 2f), size = new(each, rect.Height - 2f);
            ImGui.SetCursorScreenPos(min);
            ImGui.PushID(i);
            bool clicked = ImGui.InvisibleButton("tab", size);
            bool hot = ImGui.IsItemHovered();
            if (hot && ImGui.IsMouseClicked(ImGuiMouseButton.Middle)) close = tabs[i];
            DrawTab(draw, tabs[i], i == state.Tabs.Active, min, size, hot, clicked, ref close);
            ImGui.PopID();
        }

        if (close is not null) state.RequestCloseTab(close);
    }

    private void DrawTab(ImDrawListPtr draw, FileTab tab, bool front, Vector2 min, Vector2 size, bool hot, bool clicked, ref FileTab? close)
    {
        Vector2 max = min + size;
        Vector4 fill = front ? Theme.Area : hot ? Theme.TabIdleHover : Theme.TabIdle;
        draw.AddRectFilled(min, max, ImGui.GetColorU32(fill), Theme.WidgetRounding, ImDrawFlags.RoundCornersTop);
        if (front) draw.AddRectFilled(min, new Vector2(max.X, min.Y + 2f), ImGui.GetColorU32(Theme.Accent), Theme.WidgetRounding, ImDrawFlags.RoundCornersTop);

        Vector2 cross = new(max.X - Cross - 6f, min.Y + (size.Y - Cross) / 2f + 1f);
        bool overCross = hot && ImGui.IsMouseHoveringRect(cross, cross + new Vector2(Cross));
        bool dirty = tab.Dirty;
        if (overCross || (hot || front) && !dirty) Cross_(draw, cross, overCross);
        else if (dirty) draw.AddCircleFilled(cross + new Vector2(Cross / 2f), 3.5f, ImGui.GetColorU32(Theme.Warn));
        if (overCross && ImGui.IsMouseReleased(ImGuiMouseButton.Left)) close = tab;
        else if (clicked && !overCross) state.Show(tab);

        float room = size.X - Cross - 22f;
        string name = Props.Elide(tab.Name, Math.Max(room, 20f));
        Vector2 text = new(min.X + 10f, min.Y + (size.Y - ImGui.GetTextLineHeight()) / 2f + 1f);
        draw.AddText(text, ImGui.GetColorU32(front || hot ? Theme.TextBright : Theme.TextDim), name);
        if (hot && name != tab.Name) Tooltip.Show(tab.Path);
    }

    private static void Cross_(ImDrawListPtr draw, Vector2 at, bool hot)
    {
        Vector2 c = at + new Vector2(Cross / 2f);
        if (hot) draw.AddRectFilled(at, at + new Vector2(Cross), ImGui.GetColorU32(Theme.ButtonHover), 3f);
        uint color = ImGui.GetColorU32(hot ? Theme.TextBright : Theme.TextDim);
        draw.AddLine(c + new Vector2(-3.5f, -3.5f), c + new Vector2(3.5f, 3.5f), color, 1.2f);
        draw.AddLine(c + new Vector2(-3.5f, 3.5f), c + new Vector2(3.5f, -3.5f), color, 1.2f);
    }
}
