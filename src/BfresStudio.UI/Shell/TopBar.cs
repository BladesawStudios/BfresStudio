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

        Logo(draw, origin + new Vector2(18f, height / 2f + 3f));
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

    // A small cube, the three visible faces of a model's bounding box in the accent colour, with two wisps of steam rising from it: the cafe in BinaryCafeRESource.
    private static void Logo(ImDrawListPtr draw, Vector2 c)
    {
        const float r = 7f;
        uint steam = ImGui.GetColorU32(Theme.Text with { W = 0.7f });
        for (int i = 0; i < 2; i++)
        {
            // Each wisp is an S: it leans one way, then the other, and the two are out of step.
            float x = c.X + (i == 0 ? -2.6f : 2.6f), wiggle = i == 0 ? 2.2f : -2.2f, start = c.Y - r - 1.5f;
            draw.AddBezierCubic(new Vector2(x, start), new Vector2(x + wiggle, start - 2.2f), new Vector2(x - wiggle, start - 4.2f), new Vector2(x, start - 6.5f), steam, 1.2f, 12);
        }
        Vector2 top = c + new Vector2(0, -r), upperRight = c + new Vector2(r * 0.87f, -r / 2f), lowerRight = c + new Vector2(r * 0.87f, r / 2f), bottom = c + new Vector2(0, r), lowerLeft = c + new Vector2(-r * 0.87f, r / 2f), upperLeft = c + new Vector2(-r * 0.87f, -r / 2f);
        draw.AddConvexPolyFilled(ref new[] { top, upperRight, c, upperLeft }[0], 4, ImGui.GetColorU32(Theme.AccentHover));
        draw.AddConvexPolyFilled(ref new[] { upperLeft, c, bottom, lowerLeft }[0], 4, ImGui.GetColorU32(Theme.Accent));
        draw.AddConvexPolyFilled(ref new[] { c, upperRight, lowerRight, bottom }[0], 4, ImGui.GetColorU32(Theme.AccentActive));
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
