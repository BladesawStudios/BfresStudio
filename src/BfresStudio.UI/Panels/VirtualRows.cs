using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Draws the rows of a long list that are in sight, in the scrolling area it is called in.</summary>
/// <remarks>
/// Every row is of one height. <see cref="Draw"/> is for a list that fills its area from the top, and draws each row with the cursor at its place and an id of its own. For a list that follows other things,
/// <see cref="Begin"/> gives the rows to draw one under another from where the first of them goes, and <see cref="End"/> leaves the cursor under the whole list.
/// </remarks>
internal static class VirtualRows
{
    // The cursor jumps over the rows above the ones in view.
    public static (int First, int Last, float Start) Begin(int count, float row)
    {
        float start = ImGui.GetCursorPosY();
        int first = Math.Max(0, (int)(ImGui.GetScrollY() / row) - 1);
        int last = Math.Min(count, first + (int)(ImGui.GetWindowHeight() / row) + 3);
        ImGui.SetCursorPosY(start + first * row);
        return (first, last, start);
    }

    // The cursor jumps over the rows below, so the scroll bar still spans the whole list.
    public static void End(int count, float row, float start)
    {
        ImGui.SetCursorPosY(start + count * row);
        ImGui.Dummy(Vector2.Zero);
    }

    public static void Draw(int count, float row, float height, Action<int> draw)
    {
        int first = Math.Max(0, (int)(ImGui.GetScrollY() / row)), last = Math.Min(count, first + (int)(height / row) + 2);
        for (int i = first; i < last; i++)
        {
            ImGui.SetCursorPos(new Vector2(0, i * row));
            ImGui.PushID(i);
            draw(i);
            ImGui.PopID();
        }

        ImGui.SetCursorPos(new Vector2(0, count * row));
        ImGui.Dummy(Vector2.Zero);
    }
}
