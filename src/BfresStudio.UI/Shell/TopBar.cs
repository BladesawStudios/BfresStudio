using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The strip along the top edge: the application name and its menus.</summary>
/// <remarks>It is flat and square-cornered, as dark as the gaps between areas. <see cref="Draw"/> returns true when the user chose Quit.</remarks>
public sealed class TopBar
{
    private const string FileMenu = "file menu";

    public bool Draw(Rect rect)
    {
        bool quit = false;
        Area.Begin("Top Bar", rect, Theme.Gap, 0f);
        ImGui.SetCursorPos(new Vector2(10, 5));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8, 2));
        ImGui.PushFont(Fonts.Strong);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("BfresStudio");
        ImGui.PopFont();
        ImGui.SameLine(0, 18);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0);
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        if (ImGui.Button("File")) ImGui.OpenPopup(FileMenu);
        if (ImGui.BeginPopup(FileMenu))
        {
            if (ImGui.MenuItem("Quit", "Alt+F4")) quit = true;
            ImGui.EndPopup();
        }

        ImGui.PopStyleColor();
        ImGui.PopStyleVar(3);
        Area.End();
        return quit;
    }
}
