using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Draws the rows of a long list that are in sight, in the scrolling area it is called in.</summary>
/// <remarks>Every row is of one height. Each is drawn with the cursor at its place and an id of its own.</remarks>
internal static class VirtualRows
{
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
