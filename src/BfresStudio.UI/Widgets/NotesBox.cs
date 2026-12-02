using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A box that scrolls and shows the notes of a release, written in Markdown.</summary>
/// <remarks>It takes the width there is. Fitted, it is as tall as its text up to a limit; otherwise it takes the height there is less what is kept free under it. A link in the notes goes to <c>open</c>.</remarks>
internal static class NotesBox
{
    public static void Draw(string markdown, float below, bool fitted, Action<string> open)
    {
        IReadOnlyList<MarkdownBlock> blocks = MarkdownParser.Parse(markdown);
        Vector2 padding = Theme.DialogPadding / 2f;
        float width = ImGui.GetContentRegionAvail().X - padding.X * 2f - ImGui.GetStyle().ScrollbarSize;
        float height = -below;
        if (fitted) height = MathF.Min(MarkdownView.Height(blocks, width) + padding.Y * 2f, Theme.NotesHeight);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.Field);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, padding);
        ImGui.BeginChild("notes", new Vector2(0f, height), ImGuiChildFlags.AlwaysUseWindowPadding);
        MarkdownView.Draw(blocks, width, open);
        ImGui.EndChild();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor();
    }
}
