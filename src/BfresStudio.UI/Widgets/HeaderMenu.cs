using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A drop-down button for an area header: a flat button with a small arrow that opens a popup under itself.</summary>
/// <remarks>Use it as <c>if (HeaderMenu.Begin("View")) { ... HeaderMenu.End(); }</c>. The popup's ID is the label, so each header menu needs a distinct one within its area.</remarks>
public static class HeaderMenu
{
    private const float ArrowSpace = 22f;

    public static bool Begin(string label)
    {
        Vector2 size = new(ImGui.CalcTextSize(label).X + 16f + ArrowSpace, ImGui.GetFrameHeight());
        Vector2 min = ImGui.GetCursorScreenPos();
        ImGui.PushStyleColor(ImGuiCol.Button, Theme.Button);
        bool clicked = ImGui.Button(label + "##menu", size);
        ImGui.PopStyleColor();
        Vector2 arrow = new(min.X + size.X - 14f, min.Y + size.Y / 2f);
        ImGui.GetWindowDrawList().AddTriangleFilled(arrow + new Vector2(-4, -2), arrow + new Vector2(4, -2), arrow + new Vector2(0, 3), ImGui.GetColorU32(Theme.TextDim));
        if (clicked) ImGui.OpenPopup(label);
        ImGui.SetNextWindowPos(new Vector2(min.X, min.Y + size.Y + 3f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(4, 4));
        bool open = ImGui.BeginPopup(label);
        if (!open) ImGui.PopStyleVar();
        return open;
    }

    public static void End()
    {
        ImGui.EndPopup();
        ImGui.PopStyleVar();
    }
}
