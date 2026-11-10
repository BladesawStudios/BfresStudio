using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The strip along the top edge: the application name and its menus.</summary>
/// <remarks>It is flat and square-cornered, as dark as the gaps between areas. The File menu opens a file and the preferences through the state; <see cref="Draw"/> returns true when the user chose Quit.</remarks>
public sealed class TopBar(StudioState state)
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
        ImGui.SetNextWindowPos(new Vector2(ImGui.GetItemRectMin().X, ImGui.GetItemRectMax().Y + 3f));
        ImGui.SetNextWindowSizeConstraints(new Vector2(190, 0), new Vector2(float.MaxValue, float.MaxValue));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(4, 4));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(6, 5));
        bool menu = ImGui.BeginPopup(FileMenu);
        if (menu)
        {
            if (ImGui.MenuItem("Open...", "Ctrl+O")) state.RequestOpen();
            if (ImGui.MenuItem("Preferences...", "Ctrl+,")) state.SettingsOpen = true;
            ImGui.Separator();
            if (ImGui.MenuItem("Quit", "Alt+F4")) quit = true;
            ImGui.EndPopup();
        }

        ImGui.PopStyleVar(2);

        ImGui.PopStyleColor();
        ImGui.PopStyleVar(2);
        Area.End();
        return quit;
    }
}
