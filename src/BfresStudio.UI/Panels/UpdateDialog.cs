using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that offers a newer release: its notes, and whether to install it, see its page, skip it or leave it for later.</summary>
/// <remarks>A modal popup. While the release downloads it shows how far it is and offers only to cancel. A copy of the studio that is not installed offers the release's page in place of installing.</remarks>
public sealed class UpdateDialog(StudioState state)
{
    private const string Title = "Update Available";
    private bool _opened;

    // free: nothing else is being asked of the user.
    public void Draw(System.Numerics.Vector2 window, bool free)
    {
        UpdateState updates = state.Updates;
        if (updates.Offer is not { } offer || !free)
        {
            _opened = false;
            return;
        }

        if (!Modal.Begin(Title, ref _opened, window, Theme.UpdateDialog))
        {
            // Something else shut the window: a download goes on, so the window is opened again.
            if (updates.Downloaded is null) updates.Later();
            else _opened = false;
            return;
        }

        ImGui.TextWrapped($"BfresStudio {offer.Version.ToString(3)} is available. This is {AppVersion.Text}.");
        ImGui.Dummy(Theme.DialogGap);
        NotesBox.Draw(offer.Notes.Length > 0 ? offer.Notes : "The release has no notes.", Theme.DialogButtonRow + Theme.DialogGap.Y);
        ImGui.Dummy(Theme.DialogGap);
        if (updates.Downloaded is { } done) Downloading(updates, done);
        else Choices(updates);
        if (updates.Offer is null) ImGui.CloseCurrentPopup();
        Modal.End();
    }

    private static void Downloading(UpdateState updates, float done)
    {
        ImGui.ProgressBar(done, new System.Numerics.Vector2(-Theme.DialogButton.X - ImGui.GetStyle().ItemSpacing.X, 0f), $"Downloading  {done * 100f:0}%");
        ImGui.SameLine();
        if (ImGui.Button("Cancel", Theme.DialogButton) || ImGui.IsKeyPressed(ImGuiKey.Escape)) updates.Cancel();
    }

    private static void Choices(UpdateState updates)
    {
        if (updates.Installable)
        {
            if (ImGui.Button("Install and Restart", Theme.DialogWideButton)) updates.Install();
            ImGui.SameLine();
        }

        if (ImGui.Button("Release Page", Theme.DialogButton)) updates.ShowPage();
        ImGui.SameLine();
        if (ImGui.Button("Skip Version", Theme.DialogButton)) updates.Skip();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Not offered again at start; Check for Updates still finds it.");
        ImGui.SameLine();
        if (ImGui.Button("Later", Theme.DialogButton) || ImGui.IsKeyPressed(ImGuiKey.Escape)) updates.Later();
    }
}
