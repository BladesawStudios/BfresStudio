using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Updates page of the preferences: the version running, where it is, and looking for a newer one.</summary>
/// <remarks>Looking at start is a preference; the button looks at once and the line under it says what was found.</remarks>
internal static class UpdatesPage
{
    public static void Draw(StudioState state)
    {
        using Section section = Section.Begin("Updates");
        if (!section.Open) return;
        UpdateState updates = state.Updates;
        Props.Value("Version", AppVersion.Text);
        if (InstallFolder.Is(AppContext.BaseDirectory)) Props.Clipped("Installed In", InstallFolder.Default);
        else Note.Draw("Not installed: updates come from the release page.");
        ImGui.Dummy(new Vector2(0, 4));
        bool atStart = state.Settings.Updates.CheckAtStart;
        if (ImGui.Checkbox("Check for updates when the studio starts", ref atStart)) state.Settings.Updates.CheckAtStart = atStart;
        if (ImGui.IsItemHovered()) Tooltip.Show("Asks GitHub once a day. Nothing about you is sent.");
        ImGui.Dummy(new Vector2(0, 4));
        ImGui.BeginDisabled(updates.Checking);
        if (ImGui.Button("Check for Updates", Theme.DialogWideButton)) updates.RequestCheck();
        ImGui.EndDisabled();
        if (updates.Status is { } status) Note.Draw(status);
    }
}
