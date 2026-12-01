using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The strip along the top edge, which is also the window's title bar: the logo, the menus, the open file's name and, when the app draws the title bar itself, the window buttons.</summary>
/// <remarks>
/// It is flat and square-cornered, as dark as the gaps between areas. The File menu opens a file and the preferences and looks for updates through the state; <see cref="Draw"/> returns true when the user chose Quit.
/// When <see cref="StudioState.CustomTitleBar"/> is set the empty stretch between the menus and the window buttons is reported as the region that drags the window, and the buttons
/// minimise, maximise or restore, and close it through the state.
/// </remarks>
public sealed class TopBar(StudioState state, uint logo)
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
        if (PopupMenu.Begin(FileMenu, 250f))
        {
            quit = FileItems();
            PopupMenu.End();
        }

        ImGui.SameLine(0f, 2f);
        if (ImGui.Button("Edit")) ImGui.OpenPopup(EditMenu);
        float menuEnd = ImGui.GetItemRectMax().X - origin.X;
        ImGui.SetNextWindowPos(new Vector2(ImGui.GetItemRectMin().X, ImGui.GetItemRectMax().Y + 3f));
        if (PopupMenu.Begin(EditMenu, 270f))
        {
            if (ImGui.MenuItem(state.UndoLabel is { } undo ? $"Undo {undo}" : "Undo", "Ctrl+Z", false, state.UndoLabel is not null)) state.Undo();
            if (ImGui.MenuItem(state.RedoLabel is { } redo ? $"Redo {redo}" : "Redo", "Ctrl+Shift+Z", false, state.RedoLabel is not null)) state.Redo();
            ImGui.Separator();
            string? target = DeleteSelection.Target(state);
            if (ImGui.MenuItem(target is null ? "Delete" : $"Delete {target}", "Delete", false, target is not null)) DeleteSelection.Run(state);
            PopupMenu.End();
        }

        ImGui.PopStyleVar(2);
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(2);

        float buttons = state.Window.CustomTitleBar ? ButtonWidth * 3f : 0f, right = rect.Width - buttons;
        string title = state.Document is { } document ? Path.GetFileName(document.Path) + (state.Dirty ? " *" : "") : "BfresStudio";
        string shown = Props.Elide(title, Math.Max(40f, right - menuEnd - 40f));
        Vector2 size = ImGui.CalcTextSize(shown);
        float center = Math.Clamp(rect.Width / 2f, menuEnd + 20f + size.X / 2f, Math.Max(right - 20f - size.X / 2f, menuEnd + 20f + size.X / 2f));
        draw.AddText(origin + new Vector2(center - size.X / 2f, (height - size.Y) / 2f), ImGui.GetColorU32(Theme.TextDim), shown);

        if (state.Window.CustomTitleBar)
        {
            state.Window.TitleDragRegion = (menuEnd + 6f, right, height);
            CaptionButtons(draw, origin, rect.Width, height);
        }

        Area.End();
        return quit;
    }

    // The File menu's entries; true when the user chose Quit.
    private bool FileItems()
    {
        if (ImGui.MenuItem("Open...", "Ctrl+O")) state.RequestOpen();
        if (ImGui.MenuItem("Save", "Ctrl+S", false, state.Document?.Editor is not null && state.Dirty)) state.RequestSave();
        if (ImGui.MenuItem("Save As...", "Ctrl+Shift+S", false, state.Document?.Editor is not null)) state.RequestSaveAs();
        ImGui.Separator();
        bool editable = state.Document is { Editor: not null, Models.Count: > 0 }, modelled = state.Document is { Models.Count: > 0 };
        if (ImGui.MenuItem("Replace from glTF...", null, false, editable)) state.ModelExchange.RequestImport();
        if (ImGui.MenuItem("Add from glTF...", null, false, editable)) state.ModelExchange.RequestImport(true);
        if (ImGui.MenuItem("Import Animations...", null, false, modelled)) state.Animations.Exchange.RequestImport();
        if (ImGui.MenuItem("Export Model...", null, false, modelled)) state.ModelExchange.OpenExport();
        ImGui.Separator();
        if (ImGui.MenuItem("Preferences...", "Ctrl+,")) state.SettingsOpen = true;
        if (ImGui.MenuItem("Check for Updates...", null, false, !state.Updates.Checking)) state.Updates.RequestCheck();
        ImGui.Separator();
        return ImGui.MenuItem("Quit", "Alt+F4");
    }

    // The application's icon, a little larger than the old badge so the cube reads.
    private void Logo(ImDrawListPtr draw, Vector2 c)
    {
        const float half = 11f;
        if (logo == 0) return;
        draw.AddImage((IntPtr)logo, c - new Vector2(half), c + new Vector2(half));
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
                case 1 when state.Window.Maximized:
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

            if (clicked) state.Window.Request(commands[i]);
        }
    }
}
