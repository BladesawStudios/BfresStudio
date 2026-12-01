using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A line of text in the middle of a span.</summary>
/// <remarks>The span starts at <c>left</c>, a cursor position of the window, and is <c>width</c> wide; text wider than <c>room</c> is cut to it with dots.</remarks>
internal static class CenteredText
{
    public static void Draw(string text, Vector4 color, float left, float width, float room)
    {
        string shown = Props.Elide(text, room);
        ImGui.SetCursorPosX(left + Math.Max(0f, (width - ImGui.CalcTextSize(shown).X) / 2f));
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(shown);
        ImGui.PopStyleColor();
    }
}
