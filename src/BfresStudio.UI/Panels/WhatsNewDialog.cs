using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that says what changed, shown once when a new version first runs.</summary>
/// <remarks>A <see cref="Dialog"/>.</remarks>
public sealed class WhatsNewDialog(StudioState state)
{
    private readonly Dialog _window = new(Theme.UpdateMinimum);

    // free means no other window is waiting on the user.
    public void Draw(System.Numerics.Vector2 window, bool free)
    {
        if (state.Updates.News is not { } news || !free)
        {
            _window.Away();
            return;
        }

        if (!_window.Begin("What's New", window, Theme.UpdateDialog))
        {
            state.Updates.CloseNews();
            return;
        }

        ImGui.TextWrapped($"BfresStudio was updated to {news.Version}.");
        ImGui.Dummy(Theme.DialogGap);
        NotesBox.Draw(news.Notes, Theme.DialogButtonRow + Theme.DialogGap.Y, !_window.Resized, state.Updates.OpenLink);
        ImGui.Dummy(Theme.DialogGap);
        if (ImGui.Button("Close", Theme.DialogButton))
        {
            _window.Close();
            state.Updates.CloseNews();
        }

        _window.End();
    }
}
