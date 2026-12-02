using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The preferences window: a category list at the left and the category's settings at the right.</summary>
/// <remarks>
/// A <see cref="Dialog"/> that grows to hold the page showing. Changes apply at once to <see cref="StudioSettings"/>, which the app saves when it changes, so there is no apply or cancel. Navigation holds the
/// viewport controls, Interface its size and background, Game where the user's game files are and Updates what version runs.
/// </remarks>
public sealed class SettingsWindow(StudioState state)
{
    private static readonly string[] Categories = ["Navigation", "Interface", "Game", "Updates"];

    private readonly Dialog _window = new(Theme.PreferencesMinimum, Vector2.Zero);
    private int _category;

    // free means no other window is waiting on the user.
    public void Draw(Vector2 window, bool free)
    {
        if (!state.SettingsOpen || !free)
        {
            _window.Away();
            return;
        }

        if (!_window.Begin("Preferences", window, Theme.PreferencesDialog))
        {
            state.SettingsOpen = false;
            return;
        }

        float sidebar = Sidebar();
        ImGui.SameLine(0f, 0f);
        float page = Page();
        _window.End(MathF.Max(sidebar, page));
    }

    // Returns the height needed.
    private float Sidebar()
    {
        Pane.Begin("categories", new Vector2(Theme.SidebarWidth, 0f), Theme.TabIdle, Theme.PagePadding);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        Vector2 size = new(ImGui.GetContentRegionAvail().X, Theme.SidebarRowHeight);
        for (int i = 0; i < Categories.Length; i++)
        {
            Vector2 at = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton("##category" + i, size)) _category = i;
            bool on = i == _category, hot = ImGui.IsItemHovered();
            if (on || hot) draw.AddRectFilled(at, at + size, ImGui.GetColorU32(on ? Theme.Accent : Theme.TabIdleHover), Theme.WidgetRounding);
            draw.AddText(at + new Vector2(10f, (size.Y - ImGui.GetFontSize()) / 2f), ImGui.GetColorU32(on ? Theme.TextBright : Theme.Text), Categories[i]);
        }

        float needed = Categories.Length * (Theme.SidebarRowHeight + ImGui.GetStyle().ItemSpacing.Y) + Theme.PagePadding.Y * 2f;
        Pane.End();
        return needed;
    }

    // Returns the height needed.
    private float Page()
    {
        Pane.Begin("page" + _category, Vector2.Zero, Theme.TabBody, Theme.PagePadding);
        if (_category == 0) NavigationPage.Draw(state.Settings);
        else if (_category == 1) InterfacePage.Draw(state);
        else if (_category == 2) GamePage.Draw(state);
        else UpdatesPage.Draw(state);
        float needed = ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + Theme.PagePadding.Y;
        Pane.End();
        return needed;
    }
}
