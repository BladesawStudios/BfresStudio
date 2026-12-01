using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A button that is only an icon, which brightens under the pointer and says what it does in a tooltip.</summary>
/// <remarks>It has no face of its own, so it sits on a row or a bar as part of it.</remarks>
internal static class IconButton
{
    // The cross that takes a row away.
    public static bool Cross(string id, Vector2 size, string tip)
    {
        Vector2 min = ImGui.GetCursorScreenPos();
        bool clicked = ImGui.InvisibleButton(id, size), hot = ImGui.IsItemHovered();
        if (hot) Tooltip.Show(tip);
        Icons.Cross(ImGui.GetWindowDrawList(), min + size / 2f, ImGui.GetColorU32(hot ? Theme.TextBright : Theme.TextDim));
        return clicked;
    }
}
