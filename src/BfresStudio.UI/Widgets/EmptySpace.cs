using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Clicks on the blank parts of an area, which let go of what is picked.</summary>
/// <remarks>Asked after the area's widgets are drawn. A click one of them takes does not count, nor does one that closes a popup.</remarks>
internal static class EmptySpace
{
    // Clicks between the two heights never count: details of the pick, whose labels are not widgets.
    public static bool Clicked(float keepFrom, float keepTo)
    {
        if (!ImGui.IsMouseClicked(ImGuiMouseButton.Left) || !ImGui.IsWindowHovered() || ImGui.IsAnyItemHovered()) return false;
        float y = ImGui.GetMousePos().Y;
        return y < keepFrom || y >= keepTo;
    }
}
