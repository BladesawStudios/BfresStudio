using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Game page of the preferences: the romfs folders of the user's games, and the cache made from them.</summary>
/// <remarks>Each romfs path is a row with a cross that takes it off the list; one whose folder is gone is dimmed and says so. The folders themselves are never touched.</remarks>
internal static class GamePage
{
    public static void Draw(StudioState state)
    {
        Paths(state);
        Cache(state);
    }

    private static void Paths(StudioState state)
    {
        using Section section = Section.Begin("Romfs Paths");
        if (!section.Open) return;
        Note.Draw("Add the romfs folder of each game you mod.");
        string? remove = null;
        IReadOnlyList<string> sources = state.Settings.RomfsPaths;
        for (int i = 0; i < sources.Count; i++)
            if (Row(sources[i], i)) remove = sources[i];
        if (remove is not null) state.Settings.RemoveRomfsPath(remove);
        if (ImGui.Button("Add Folder...", Theme.DialogButton)) state.RequestBrowseRomfs();
        if (state.Shaded is { Status.Length: > 0 } shaded) Note.Draw(shaded.Status);
    }

    // One path with its cross at the right; true when the cross was pressed.
    private static bool Row(string path, int index)
    {
        bool exists = Directory.Exists(path);
        Vector2 cross = new(Theme.SmallButton, ImGui.GetFrameHeight());
        float room = ImGui.GetContentRegionAvail().X - Props.RightInset - cross.X;
        float right = ImGui.GetCursorPosX() + room;
        string whole = path + (exists ? "" : "  (missing)"), shown = Props.Fit(whole, room - ImGui.GetStyle().ItemSpacing.X);
        ImGui.AlignTextToFramePadding();
        ImGui.PushStyleColor(ImGuiCol.Text, exists ? Theme.TextBright : Theme.TextDim);
        ImGui.TextUnformatted(shown);
        ImGui.PopStyleColor();
        if (shown != whole && ImGui.IsItemHovered()) Tooltip.Show(whole);
        ImGui.SameLine();
        ImGui.SetCursorPosX(right);
        return IconButton.Cross("##source" + index, cross, "Remove");
    }

    private static void Cache(StudioState state)
    {
        using Section section = Section.Begin("Game Cache");
        if (!section.Open) return;
        Note.Draw("Speeds up the decompiled view. Safe to delete.");
        Props.Clipped("Folder", GameCache.Folder);
        Props.Value("Size", $"{GameCache.Size() / 1048576.0:N1} MB");
        if (ImGui.Button("Delete Cache", Theme.DialogButton)) state.ClearGameCache();
    }
}
