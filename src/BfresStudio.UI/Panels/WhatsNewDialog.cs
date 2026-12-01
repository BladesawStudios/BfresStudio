using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that says what changed, shown once when a new version first runs.</summary>
/// <remarks>A modal popup that Close or Escape shuts.</remarks>
public sealed class WhatsNewDialog(StudioState state)
{
    private const string Title = "What's New";
    private bool _opened;

    // free: nothing else is being asked of the user.
    public void Draw(System.Numerics.Vector2 window, bool free)
    {
        if (state.Updates.News is not { } news || !free)
        {
            _opened = false;
            return;
        }

        if (!Modal.Begin(Title, ref _opened, window, Theme.UpdateDialog))
        {
            state.Updates.CloseNews();
            return;
        }

        ImGui.TextWrapped($"BfresStudio was updated to {news.Version}.");
        ImGui.Dummy(Theme.DialogGap);
        NotesBox.Draw(news.Notes, Theme.DialogButtonRow + Theme.DialogGap.Y);
        ImGui.Dummy(Theme.DialogGap);
        if (ImGui.Button("Close", Theme.DialogButton) || ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            ImGui.CloseCurrentPopup();
            state.Updates.CloseNews();
        }

        Modal.End();
    }
}
