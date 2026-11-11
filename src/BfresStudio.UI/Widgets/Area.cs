using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A rounded, flat region of the window with an optional header strip: the unit the shell lays the interface out in.</summary>
/// <remarks>
/// An area is an ImGui window with no title bar, no movement and no saved settings, placed by the shell every frame. <see cref="Begin"/> and <see cref="End"/> bracket it; a header is
/// drawn with <see cref="BeginHeader"/> and <see cref="EndHeader"/> around the widgets it holds, and a scrolling body with <see cref="BeginBody"/> and <see cref="EndBody"/>.
/// </remarks>
public static class Area
{
    private const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoBringToFrontOnFocus
        | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoNav;

    public static void Begin(string id, Rect rect, Vector4 background, float rounding = Theme.AreaRounding)
    {
        ImGui.SetNextWindowPos(rect.Min);
        ImGui.SetNextWindowSize(rect.Size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, rounding);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, background);
        ImGui.Begin(id, Flags);
    }

    public static void End()
    {
        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(2);
    }

    // The header is a strip a step lighter than the body, rounded at the top; the cursor is left inside it, vertically centred for a row of buttons.
    public static void BeginHeader()
    {
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        Vector2 origin = ImGui.GetWindowPos();
        float width = ImGui.GetWindowWidth();
        draw.AddRectFilled(origin, origin + new Vector2(width, Theme.HeaderHeight), ImGui.GetColorU32(Theme.Header), Theme.AreaRounding, ImDrawFlags.RoundCornersTop);
        draw.AddLine(origin + new Vector2(0, Theme.HeaderHeight), origin + new Vector2(width, Theme.HeaderHeight), ImGui.GetColorU32(Theme.Separator));
        ImGui.SetCursorPos(new Vector2(6, 5));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8, 3));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(4, 0));
    }

    public static void EndHeader()
    {
        ImGui.PopStyleVar(2);
        ImGui.SetCursorPos(new Vector2(0, Theme.HeaderHeight + 1));
    }

    public static void BeginBody(string id)
    {
        Vector2 size = ImGui.GetContentRegionAvail();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(8, 8));
        ImGui.BeginChild(id, size, ImGuiChildFlags.AlwaysUseWindowPadding);
    }

    public static void EndBody()
    {
        ImGui.EndChild();
        ImGui.PopStyleVar();
    }
}
