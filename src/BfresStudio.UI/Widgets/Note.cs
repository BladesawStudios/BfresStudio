using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A block of text that says something about what is around it, wrapped to the room there is.</summary>
/// <remarks>It is dim unless a colour is given. A word or two sharing a line with a control is plain dim text, not a note.</remarks>
public static class Note
{
    public static void Draw(string text, Vector4? color = null)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, color ?? Theme.TextDim);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + MathF.Max(1f, ImGui.GetContentRegionAvail().X - Props.RightInset));
        // Unformatted, since the text may hold percent signs.
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    }
}
