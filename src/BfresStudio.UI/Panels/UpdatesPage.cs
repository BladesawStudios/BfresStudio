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
        GeneralPage.Dim($"BfresStudio {AppVersion.Text}");
        GeneralPage.Dim(InstallFolder.Is(AppContext.BaseDirectory)
            ? $"Installed in {InstallFolder.Default}"
            : "This copy is not installed, so updates are downloaded from their release's page.");
        ImGui.Dummy(new Vector2(0, 4));
        bool atStart = state.Settings.Updates.CheckAtStart;
        if (ImGui.Checkbox("Check for updates when the studio starts", ref atStart)) state.Settings.Updates.CheckAtStart = atStart;
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("At most once a day. It asks GitHub for the latest release and sends nothing about you or your files.");
        ImGui.Dummy(new Vector2(0, 4));
        ImGui.BeginDisabled(updates.Checking);
        if (ImGui.Button("Check for Updates", Theme.DialogWideButton)) updates.RequestCheck();
        ImGui.EndDisabled();
        if (updates.Status is { } status) GeneralPage.Dim(status);
    }
}
