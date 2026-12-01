using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A box of plain text that scrolls, for the notes of a release.</summary>
/// <remarks>It takes the width there is and the height there is less what is kept free under it.</remarks>
internal static class NotesBox
{
    public static void Draw(string text, float below)
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.Field);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Theme.DialogPadding / 2f);
        ImGui.BeginChild("notes", new Vector2(0f, -below), ImGuiChildFlags.AlwaysUseWindowPadding);
        ImGui.PushTextWrapPos(0f);
        // Unformatted, since notes may hold percent signs.
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndChild();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor();
    }
}
