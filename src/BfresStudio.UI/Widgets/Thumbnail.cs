using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The square a thumbnail sits on in a grid, and the line that marks it.</summary>
/// <remarks>The outline is drawn after the picture, so the picture never covers it.</remarks>
internal static class Thumbnail
{
    public static void Back(ImDrawListPtr draw, Vector2 min, Vector2 max) => draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Field), Theme.WidgetRounding);

    public static void Outline(ImDrawListPtr draw, Vector2 min, Vector2 max, bool picked, bool hot)
    {
        if (picked) draw.AddRect(min, max, ImGui.GetColorU32(Theme.Accent), Theme.WidgetRounding, ImDrawFlags.None, 2f);
        else if (hot) draw.AddRect(min, max, ImGui.GetColorU32(Theme.TileHover), Theme.WidgetRounding, ImDrawFlags.None, 1f);
    }
}
