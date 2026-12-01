using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A window over the interface that takes all input until it is shut, with a title bar to drag it by, a close button and edges to resize it by.</summary>
/// <remarks>
/// <see cref="Begin"/> is called each frame the window is wanted and gives true while there is content to draw, which <see cref="End"/> then closes; <see cref="Away"/> is called in a frame it is not wanted.
/// Begin gives false once the user has shut the window, with the button or Escape, or another window has taken its place. It opens in the middle at the size asked for. A height of 0 follows the content, and
/// a height given to End makes the window grow to hold that much. Once the user resizes it, its size is theirs until it opens again or another size is asked for. It stays under the top bar, is never larger
/// than the room there, and scrolls what does not fit.
/// </remarks>
internal sealed class Dialog(Vector2? minimum = null, Vector2? padding = null)
{
    private Vector2 _requested, _size;
    // The height the content asked for, or 0 while there is none to go by.
    private float _height;
    private float _bottomPadding;

    public bool IsOpen { get; private set; }

    // True once the user has given the window a size of their own.
    public bool Resized { get; private set; }

    private static float TitleHeight => ImGui.GetFontSize() + Theme.DialogTitlePadding.Y * 2f;

    // The window is not wanted this frame; the next Begin opens it anew.
    public void Away() => IsOpen = false;

    // Shuts the window from its own content. If it is still wanted next frame it opens anew.
    public void Close()
    {
        ImGui.CloseCurrentPopup();
        IsOpen = false;
    }

    // A window that cannot be closed has no button for it and stays through Escape.
    public bool Begin(string title, Vector2 display, Vector2 size, bool closable = true)
    {
        bool opening = !IsOpen, fresh = opening || size != _requested;
        if (opening) ImGui.OpenPopup(title);
        if (fresh) (_requested, _height, Resized) = (size, 0f, false);
        Vector2 inside = padding ?? Theme.DialogPadding;
        Vector2? asked = Place(display, size, fresh);

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, inside);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, Theme.DialogTitlePadding);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f);
        ImGui.PushStyleColor(ImGuiCol.Border, Theme.DialogBorder);
        bool open = true;
        bool shown = closable ? ImGui.BeginPopupModal(title, ref open, ImGuiWindowFlags.NoSavedSettings) : ImGui.BeginPopupModal(title, ImGuiWindowFlags.NoSavedSettings);
        // The title bar and the border are drawn by now, and the content has the interface's own.
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(2);
        if (!shown)
        {
            ImGui.PopStyleVar();
            IsOpen = false;
            return false;
        }

        IsOpen = true;
        _bottomPadding = inside.Y;
        Follow(display, asked, fresh);
        if (!closable || !Escaped()) return true;
        Close();
        ImGui.EndPopup();
        ImGui.PopStyleVar();
        return false;
    }

    // body: the height of what is under the title bar, for a window whose content fills it and so cannot be measured from the cursor.
    public void End(float? body = null)
    {
        float needed = body is { } height ? TitleHeight + height : ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + _bottomPadding;
        if (_requested.Y <= 0f || body is not null) _height = needed;
        ImGui.EndPopup();
        ImGui.PopStyleVar();
    }

    // Sets where and how large the window is to be, and gives the size asked for, if one was.
    private Vector2? Place(Vector2 display, Vector2 size, bool fresh)
    {
        Vector2 most = Vector2.Max(Vector2.One, new Vector2(display.X - Theme.DialogMargin, display.Y - Theme.TopBarHeight - Theme.DialogMargin));
        Vector2 least = minimum ?? Theme.DialogMinimum;
        // A window that follows its content may be shorter than any other.
        if (size.Y <= 0f) least.Y = Theme.DialogShortest;
        least = Vector2.Min(least, most);
        ImGui.SetNextWindowSizeConstraints(least, most);
        if (fresh) ImGui.SetNextWindowPos(new Vector2(display.X, display.Y + Theme.TopBarHeight) / 2f, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        Vector2? asked = null;
        if (fresh) asked = size;
        else if (!Resized && _height > 0f && (size.Y <= 0f || _height > _size.Y)) asked = new Vector2(_size.X, _height);
        if (asked is not { } wanted) return null;
        wanted.X = MathF.Floor(Math.Clamp(wanted.X, least.X, most.X));
        // A height of 0 is left to ImGui, which fits it to the content.
        if (wanted.Y > 0f) wanted.Y = MathF.Floor(Math.Clamp(wanted.Y, least.Y, most.Y));
        ImGui.SetNextWindowSize(wanted);
        return wanted;
    }

    // Notes a size the user gave the window, and keeps the window where it can be reached.
    private void Follow(Vector2 display, Vector2? asked, bool fresh)
    {
        Vector2 size = ImGui.GetWindowSize(), meant = asked ?? _size;
        bool known = meant.X > 0f && meant.Y > 0f;
        if (!fresh && known && ImGui.IsMouseDown(ImGuiMouseButton.Left) && Vector2.Distance(size, meant) > 1f) Resized = true;
        bool grown = !fresh && !Resized && size.Y > _size.Y;
        _size = size;
        Vector2 at = ImGui.GetWindowPos(), kept = at;
        // A window that has just grown moves up rather than run off the bottom.
        if (grown) kept.Y = MathF.Min(kept.Y, display.Y - Theme.DialogMargin / 2f - size.Y);
        // The top bar moves the application's window, so nothing may cover it.
        kept.Y = MathF.Max(kept.Y, Theme.TopBarHeight);
        if (kept != at && !fresh) ImGui.SetWindowPos(kept);
    }

    // Escape shuts the window in front, but not while it is undoing what is typed in a field or a list of it is open.
    private static bool Escaped() => ImGui.IsKeyPressed(ImGuiKey.Escape) && !ImGui.IsAnyItemActive()
        && ImGui.IsWindowFocused(ImGuiFocusedFlags.ChildWindows | ImGuiFocusedFlags.NoPopupHierarchy);
}
