using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A box of plain text that scrolls, for the notes of a release.</summary>
/// <remarks>It takes the width there is. Fitted, it is as tall as its text up to a limit; otherwise it takes the height there is less what is kept free under it.</remarks>
internal static class NotesBox
{
    public static void Draw(string text, float below, bool fitted)
    {
        Vector2 padding = Theme.DialogPadding / 2f;
        float height = -below;
        if (fitted) height = MathF.Min(ImGui.CalcTextSize(text, false, ImGui.GetContentRegionAvail().X - padding.X * 2f).Y + padding.Y * 2f, Theme.NotesHeight);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.Field);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, padding);
        ImGui.BeginChild("notes", new Vector2(0f, height), ImGuiChildFlags.AlwaysUseWindowPadding);
        ImGui.PushTextWrapPos(0f);
        // Unformatted, since notes may hold percent signs.
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndChild();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor();
    }
}
