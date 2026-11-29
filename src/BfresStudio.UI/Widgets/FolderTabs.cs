using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A row of folder-style tabs: the active tab is the same colour as the page under it and joins it, the others are darker and sit behind.</summary>
/// <remarks>
/// <see cref="Begin"/> draws the strip at the cursor and returns the index chosen; <see cref="BeginPage"/> then starts the page as a child filling the rest of the area, drawn in the
/// tab body colour with a one-pixel seam above it that the active tab covers. Tabs share the width equally. The page always reserves its scrollbar: a page whose layout follows its width (a grid, a picture) would otherwise change size when the scrollbar appears, which changes its height, which makes the scrollbar disappear again, every frame.
/// </remarks>
public static class FolderTabs
{
    private const float TabHeight = 26f, Inset = 6f, Overlap = 1f, Rounding = 6f;

    public static bool Begin(ReadOnlySpan<string> names, ref int selected)
    {
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        Vector2 origin = ImGui.GetCursorScreenPos() + new Vector2(Inset, 6f);
        float width = ImGui.GetContentRegionAvail().X - Inset * 2f, each = width / names.Length;
        bool changed = false;
        // Idle tabs first, so the active one can be drawn over their edges.
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < names.Length; i++)
            {
                bool active = i == selected;
                if (active != (pass == 1)) continue;
                Vector2 min = origin + new Vector2(each * i, 0), max = min + new Vector2(each - (i < names.Length - 1 && !active ? 1f : 0f), TabHeight + (active ? Overlap : 0f));
                if (pass == 0)
                {
                    ImGui.SetCursorScreenPos(min);
                    if (ImGui.InvisibleButton("##tab" + names[i], new Vector2(each, TabHeight)) && selected != i)
                    {
                        selected = i;
                        changed = true;
                    }
                }

                bool hovered = !active && ImGui.IsMouseHoveringRect(min, max) && ImGui.IsWindowHovered();
                Vector4 fill = active ? Theme.TabBody : hovered ? Theme.TabIdleHover : Theme.TabIdle;
                draw.AddRectFilled(min, max, ImGui.GetColorU32(fill), Rounding, ImDrawFlags.RoundCornersTop);
                string name = Props.Elide(names[i], each - 4f);
                Vector2 text = ImGui.CalcTextSize(name);
                draw.AddText(min + new Vector2((each - text.X) / 2f, (TabHeight - text.Y) / 2f), ImGui.GetColorU32(active ? Theme.TextBright : Theme.TextDim), name);
            }

        ImGui.SetCursorScreenPos(new Vector2(origin.X - Inset, origin.Y + TabHeight));
        ImGui.Dummy(Vector2.Zero);
        return changed;
    }

    public static void BeginPage(string id)
    {
        Vector2 min = ImGui.GetCursorScreenPos(), size = ImGui.GetContentRegionAvail();
        ImGui.GetWindowDrawList().AddRectFilled(new Vector2(min.X + Inset, min.Y), min + size - new Vector2(Inset, Inset), ImGui.GetColorU32(Theme.TabBody), Rounding, ImDrawFlags.RoundCornersBottom | ImDrawFlags.RoundCornersTopRight);
        ImGui.SetCursorScreenPos(new Vector2(min.X + Inset, min.Y));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(8, 8));
        ImGui.BeginChild(id, size - new Vector2(Inset * 2f, Inset), ImGuiChildFlags.AlwaysUseWindowPadding, ImGuiWindowFlags.AlwaysVerticalScrollbar);
    }

    public static void EndPage()
    {
        ImGui.EndChild();
        ImGui.PopStyleVar();
    }
}
