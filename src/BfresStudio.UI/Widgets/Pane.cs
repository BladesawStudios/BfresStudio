using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A flat part of a window with a colour and a padding of its own, such as the list or the settings at one side of it.</summary>
/// <remarks>It scrolls what does not fit. <see cref="End"/> follows whatever is drawn in it.</remarks>
internal static class Pane
{
    public static void Begin(string id, Vector2 size, Vector4 color, Vector2 padding)
    {
        ImGui.PushStyleColor(ImGuiCol.ChildBg, color);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, padding);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 0f);
        ImGui.BeginChild(id, size, ImGuiChildFlags.AlwaysUseWindowPadding);
        // The pane has taken them by now, and what is in it has the window's own.
        ImGui.PopStyleVar(2);
        ImGui.PopStyleColor();
    }

    public static void End() => ImGui.EndChild();
}
