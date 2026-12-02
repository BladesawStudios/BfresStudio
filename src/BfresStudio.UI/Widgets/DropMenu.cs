using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A button that opens a menu below it.</summary>
/// <remarks>Begin returns true while the menu is open, and then the caller adds <see cref="PopupMenu"/> items and ends it with <see cref="PopupMenu.End"/>. The button wraps like the rest of a <see cref="Flow"/>.</remarks>
public static class DropMenu
{
    public static bool Begin(string label, string id, bool disabled = false, string? tip = null, bool first = false)
    {
        ImGui.BeginDisabled(disabled);
        bool clicked = Flow.Button(label, first);
        ImGui.EndDisabled();
        if (tip is not null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(tip);
        if (clicked) ImGui.OpenPopup(id);
        ImGui.SetNextWindowPos(new Vector2(ImGui.GetItemRectMin().X, ImGui.GetItemRectMax().Y + 2f), ImGuiCond.Appearing);
        return PopupMenu.Begin(id);
    }
}
