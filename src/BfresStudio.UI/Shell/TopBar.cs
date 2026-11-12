using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The strip along the top edge, which is also the window's title bar: the logo, the menus, the open file's name and, when the app draws the title bar itself, the window buttons.</summary>
/// <remarks>
/// It is flat and square-cornered, as dark as the gaps between areas. The File menu opens a file and the preferences through the state; <see cref="Draw"/> returns true when the user chose Quit.
/// When <see cref="StudioState.CustomTitleBar"/> is set the empty stretch between the menus and the window buttons is reported as the region that drags the window, and the buttons
/// minimise, maximise or restore, and close it through the state.
/// </remarks>
public sealed class TopBar(StudioState state)
{
    private const string FileMenu = "file menu", EditMenu = "edit menu";
    private const float ButtonWidth = 46f;

    public bool Draw(Rect rect)
    {
        bool quit = false;
        Area.Begin("Top Bar", rect, Theme.Gap, 0f);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        Vector2 origin = ImGui.GetWindowPos();
        float height = rect.Height;

        Logo(draw, origin + new Vector2(18f, height / 2f));
        ImGui.SetCursorPos(new Vector2(34, (height - ImGui.GetFrameHeight()) / 2f + 1f));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8, 2));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0);
        ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Zero);
        if (ImGui.Button("File")) ImGui.OpenPopup(FileMenu);
        ImGui.SetNextWindowPos(new Vector2(ImGui.GetItemRectMin().X, ImGui.GetItemRectMax().Y + 3f));
        ImGui.SetNextWindowSizeConstraints(new Vector2(190, 0), new Vector2(float.MaxValue, float.MaxValue));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(4, 4));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(6, 5));
        if (ImGui.BeginPopup(FileMenu))
        {
            if (ImGui.MenuItem("Open...", "Ctrl+O")) state.RequestOpen();
            if (ImGui.MenuItem("Save", "Ctrl+S", false, state.Document?.Editor is not null && state.Dirty)) state.RequestSave();
            if (ImGui.MenuItem("Save As...", "Ctrl+Shift+S", false, state.Document?.Editor is not null)) state.RequestSaveAs();
            ImGui.Separator();
            if (ImGui.MenuItem("Replace from FBX...", null, false, state.Document?.Editor is not null)) state.RequestImportFbx();
            if (ImGui.MenuItem("Add from FBX...", null, false, state.Document?.Editor is not null)) state.RequestImportFbx(true);
            if (ImGui.MenuItem("Export FBX...", null, false, state.Document is { Models.Count: > 0 })) state.FbxExportOpen = true;
            ImGui.Separator();
            if (ImGui.MenuItem("Preferences...", "Ctrl+,")) state.SettingsOpen = true;
            ImGui.Separator();
            if (ImGui.MenuItem("Quit", "Alt+F4")) quit = true;
            ImGui.EndPopup();
        }

        ImGui.SameLine(0f, 2f);
        if (ImGui.Button("Edit")) ImGui.OpenPopup(EditMenu);
        float menuEnd = ImGui.GetItemRectMax().X - origin.X;
        ImGui.SetNextWindowPos(new Vector2(ImGui.GetItemRectMin().X, ImGui.GetItemRectMax().Y + 3f));
        ImGui.SetNextWindowSizeConstraints(new Vector2(220, 0), new Vector2(float.MaxValue, float.MaxValue));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(4, 4));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(6, 5));
        if (ImGui.BeginPopup(EditMenu))
        {
            if (ImGui.MenuItem(state.UndoLabel is { } undo ? $"Undo {undo}" : "Undo", "Ctrl+Z", false, state.UndoLabel is not null)) state.Undo();
            if (ImGui.MenuItem(state.RedoLabel is { } redo ? $"Redo {redo}" : "Redo", "Ctrl+Shift+Z", false, state.RedoLabel is not null)) state.Redo();
            ImGui.Separator();
            string? target = DeleteSelection.Target(state);
            if (ImGui.MenuItem(target is null ? "Delete" : $"Delete {target}", "Delete", false, target is not null)) DeleteSelection.Run(state);
            ImGui.EndPopup();
        }

        ImGui.PopStyleVar(2);
        ImGui.PopStyleVar(2);
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(2);

        float buttons = state.CustomTitleBar ? ButtonWidth * 3f : 0f, right = rect.Width - buttons;
        string title = state.Document is { } document ? Path.GetFileName(document.Path) + (state.Dirty ? " *" : "") : "BfresStudio";
        string shown = Props.Elide(title, Math.Max(40f, right - menuEnd - 40f));
        Vector2 size = ImGui.CalcTextSize(shown);
        float center = Math.Clamp(rect.Width / 2f, menuEnd + 20f + size.X / 2f, Math.Max(right - 20f - size.X / 2f, menuEnd + 20f + size.X / 2f));
        draw.AddText(origin + new Vector2(center - size.X / 2f, (height - size.Y) / 2f), ImGui.GetColorU32(Theme.TextDim), shown);

        if (state.CustomTitleBar)
        {
            state.TitleDragRegion = (menuEnd + 6f, right, height);
            CaptionButtons(draw, origin, rect.Width, height);
        }

        Area.End();
        return quit;
    }

    // A monogram: a bold white B on a rounded accent square, lit a little from the top left.
    private static void Logo(ImDrawListPtr draw, Vector2 c)
    {
        const float half = 10f;
        Vector2 min = c - new Vector2(half), max = c + new Vector2(half);
        draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.AccentActive), 5f);
        draw.AddRectFilled(min, max - new Vector2(1f), ImGui.GetColorU32(Theme.Accent), 5f);
        draw.AddRectFilledMultiColor(min + new Vector2(1f), max - new Vector2(2f), ImGui.GetColorU32(Theme.AccentHover with { W = 0.55f }), 0u, 0u, 0u);
        ImFontPtr font = ImGui.GetFont();
        const float size = 15f;
        Vector2 text = font.CalcTextSizeA(size, float.MaxValue, 0f, "B"), at = c - text / 2f + new Vector2(0f, 0.5f);
        uint white = ImGui.GetColorU32(Theme.TextBright);
        // The face has one weight, so the letter is drawn twice, a little apart, to make it bold.
        draw.AddText(font, size, at, white, "B");
        draw.AddText(font, size, at + new Vector2(0.7f, 0f), white, "B");
    }

    private void CaptionButtons(ImDrawListPtr draw, Vector2 origin, float width, float height)
    {
        WindowCommand[] commands = [WindowCommand.Minimize, WindowCommand.ToggleMaximize, WindowCommand.Close];
        for (int i = 0; i < 3; i++)
        {
            Vector2 min = origin + new Vector2(width - ButtonWidth * (3 - i), 0), max = min + new Vector2(ButtonWidth, height);
            ImGui.SetCursorScreenPos(min);
            bool clicked = ImGui.InvisibleButton("caption" + i, new Vector2(ButtonWidth, height));
            bool hot = ImGui.IsItemHovered(), pressed = ImGui.IsItemActive();
            bool close = i == 2;
            if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(close ? Theme.Hex(pressed ? 0xb00f1c : 0xe81123) : pressed ? Theme.ButtonHover : Theme.Button));
            uint color = ImGui.GetColorU32(hot && close ? Vector4.One : Theme.Text);
            Vector2 c = (min + max) / 2f;
            switch (i)
            {
                case 0:
                    draw.AddLine(c + new Vector2(-5, 0), c + new Vector2(5, 0), color, 1f);
                    break;
                case 1 when state.WindowMaximized:
                    draw.AddRect(c + new Vector2(-5, -2), c + new Vector2(2, 5), color, 0f, ImDrawFlags.None, 1f);
                    draw.AddLine(c + new Vector2(-2, -5), c + new Vector2(5, -5), color, 1f);
                    draw.AddLine(c + new Vector2(5, -5), c + new Vector2(5, 2), color, 1f);
                    break;
                case 1:
                    draw.AddRect(c + new Vector2(-5, -5), c + new Vector2(5, 5), color, 0f, ImDrawFlags.None, 1f);
                    break;
                default:
                    draw.AddLine(c + new Vector2(-5, -5), c + new Vector2(5, 5), color, 1f);
                    draw.AddLine(c + new Vector2(-5, 5), c + new Vector2(5, -5), color, 1f);
                    break;
            }

            if (clicked) state.RequestWindow(commands[i]);
        }
    }
}
