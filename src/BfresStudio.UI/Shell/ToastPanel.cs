using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The notice on screen, in the bottom right corner of the area given, which takes no input but its own.</summary>
/// <remarks>It goes after a while, which does not run down while the pointer is over it, or when it is dismissed.</remarks>
internal sealed class ToastPanel(Notices notices)
{
    private const float Seconds = 15f;

    private Notice? _timed;
    private float _left;

    public void Draw(Rect over)
    {
        if (notices.Current is not { } notice) return;
        if (!ReferenceEquals(notice, _timed)) (_timed, _left) = (notice, Seconds);
        float width = MathF.Max(MathF.Min(Theme.ToastWidth, over.Width - Theme.ToastMargin * 2f), 1f);
        Vector2 corner = new(over.X + over.Width - Theme.ToastMargin, over.Y + over.Height - Theme.ToastMargin);
        ImGui.SetNextWindowPos(corner, ImGuiCond.Always, Vector2.One);
        ImGui.SetNextWindowSize(new Vector2(width, 0f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Theme.DialogPadding);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Theme.Header);
        ImGui.Begin("##toast", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav);
        Wrapped(notice.Title, Theme.Warn);
        ImGui.Dummy(Theme.DialogGap);
        Wrapped(notice.Body, Theme.Text);
        ImGui.Dummy(Theme.DialogGap);
        if (ImGui.Button("Dismiss", Theme.DialogButton)) notices.Dismiss();
        if (!ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem)) _left -= ImGui.GetIO().DeltaTime;
        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(2);
        if (_left <= 0f) notices.Dismiss();
    }

    // Unformatted, since a driver's log may hold percent signs.
    private static void Wrapped(string text, Vector4 colour)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, colour);
        ImGui.PushTextWrapPos(0f);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    }
}
