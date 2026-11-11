using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A drop-down button for an area header: a flat button with a small arrow that opens a popup under itself.</summary>
/// <remarks>Use it as <c>if (HeaderMenu.Begin("View")) { ... HeaderMenu.End(); }</c>. The popup's ID is the label, so each header menu needs a distinct one within its area.</remarks>
public static class HeaderMenu
{
    private const float ArrowSpace = 22f;

    /// <param name="flat">Draws it as Blender's menus are: plain text with no arrow and no background until the pointer is over it or it is open.</param>
    public static bool Begin(string label, bool flat = false)
    {
        Vector2 size = new(ImGui.CalcTextSize(label).X + 16f + (flat ? 0f : ArrowSpace), ImGui.GetFrameHeight());
        Vector2 min = ImGui.GetCursorScreenPos();
        ImGui.PushStyleColor(ImGuiCol.Button, flat && !ImGui.IsPopupOpen(label) ? Vector4.Zero : Theme.Button);
        if (flat) ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        bool clicked = ImGui.Button(label + "##menu", size);
        if (flat) ImGui.PopStyleVar();
        ImGui.PopStyleColor();
        Vector2 arrow = new(min.X + size.X - 14f, min.Y + size.Y / 2f);
        if (!flat) ImGui.GetWindowDrawList().AddTriangleFilled(arrow + new Vector2(-4, -2), arrow + new Vector2(4, -2), arrow + new Vector2(0, 3), ImGui.GetColorU32(Theme.TextDim));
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
