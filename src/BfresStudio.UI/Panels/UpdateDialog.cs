using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window that offers a newer release: its notes, and whether to install it, see its page, skip it or leave it for later.</summary>
/// <remarks>A <see cref="Dialog"/>. While the release downloads it shows how far it is, offers only to cancel and cannot be shut. A copy of the studio that is not installed offers the release's page in place of installing.</remarks>
public sealed class UpdateDialog(StudioState state)
{
    private readonly Dialog _window = new(Theme.UpdateMinimum);

    // free: nothing else is being asked of the user.
    public void Draw(System.Numerics.Vector2 window, bool free)
    {
        UpdateState updates = state.Updates;
        if (updates.Offer is not { } offer || !free)
        {
            _window.Away();
            return;
        }

        if (!_window.Begin("Update Available", window, Theme.UpdateDialog, updates.Downloaded is null))
        {
            // A download goes on whatever happens to the window, so then it is opened again.
            if (updates.Downloaded is null) updates.Later();
            return;
        }

        ImGui.TextWrapped($"BfresStudio {offer.Version.ToString(3)} is available. This is {AppVersion.Text}.");
        ImGui.Dummy(Theme.DialogGap);
        NotesBox.Draw(offer.Notes.Length > 0 ? offer.Notes : "The release has no notes.", Theme.DialogButtonRow + Theme.DialogGap.Y, !_window.Resized);
        ImGui.Dummy(Theme.DialogGap);
        if (updates.Downloaded is { } done) Downloading(updates, done);
        else Choices(updates);
        if (updates.Offer is null) _window.Close();
        _window.End();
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
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Won't be offered at startup again.");
        ImGui.SameLine();
        if (ImGui.Button("Later", Theme.DialogButton)) updates.Later();
    }
}
