using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The look of every drop-down and context menu: room around the rows, a menu at least as wide as its widest title needs, and the same rounding and border wherever it opens.</summary>
/// <remarks>Use it as <c>if (PopupMenu.Begin("id")) { ...items...; PopupMenu.End(); }</c>. Pass <c>context: true</c> to open it on a right click of the item before it. The style is pushed before the popup is begun, so it holds for every row.</remarks>
public static class PopupMenu
{
    private const int Vars = 3;

    public static bool Begin(string id, float minWidth = 230f, bool context = false)
    {
        ImGui.SetNextWindowSizeConstraints(new Vector2(minWidth, 0), new Vector2(float.MaxValue, float.MaxValue));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(8, 8));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(10, 8));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(10, 5));
        bool open = context ? ImGui.BeginPopupContextItem(id) : ImGui.BeginPopup(id);
        if (!open) ImGui.PopStyleVar(Vars);
        return open;
    }

    public static void End()
    {
        ImGui.EndPopup();
        ImGui.PopStyleVar(Vars);
    }

    /// <summary>A row with a title and a line under it saying what it does, in the dim colour; true when it was chosen.</summary>
    public static bool Item(string title, string description, float wrap = 300f)
    {
        bool chosen = ImGui.Selectable(title);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + wrap);
        ImGui.TextUnformatted(description);
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
        ImGui.Dummy(new Vector2(0, 2));
        return chosen;
    }
}
