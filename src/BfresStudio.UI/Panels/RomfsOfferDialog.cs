using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The question shown when a game folder with ZSTD dictionaries is found above an opened file: add it to the romfs paths or not.</summary>
/// <remarks>It is a modal popup, so nothing underneath reacts until it is answered. Escape means not now; a no is remembered for the session by the state so the same folder is not asked again. While unsaved changes are being asked about it stays away, and comes back afterwards.</remarks>
public sealed class RomfsOfferDialog(StudioState state)
{
    private const string Title = "Add Romfs Path";
    private bool _opened;

    public void Draw(Vector2 window)
    {
        if (state.RomfsOffer.Folder is not { } folder || state.Unsaved.Pending is not null)
        {
            _opened = false;
            return;
        }

        if (!_opened)
        {
            ImGui.OpenPopup(Title);
            _opened = true;
        }

        ImGui.SetNextWindowPos(window / 2f, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        ImGui.SetNextWindowSize(new Vector2(MathF.Min(520f, window.X - 40f), 0f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(16, 14));
        if (ImGui.BeginPopupModal(Title, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings))
        {
            ImGui.TextWrapped("A game romfs folder was found above this file:");
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextBright);
            ImGui.TextWrapped(folder);
            ImGui.PopStyleColor();
            ImGui.Dummy(new Vector2(0, 4));
            ImGui.TextWrapped(File.Exists(Path.Combine(folder, "Pack", "ZsDic.pack.zs"))
                ? "Would you like to add it to your romfs paths? Its ZSTD dictionaries open compressed files, and the decompiled view reads the game's shaders and textures from it."
                : "Would you like to add it to your romfs paths? The decompiled view reads the game's shaders and textures from it.");
            ImGui.Dummy(new Vector2(0, 8));
            bool add = ImGui.Button("Add", new Vector2(110, 0));
            ImGui.SameLine();
            bool no = ImGui.Button("Not Now", new Vector2(110, 0)) || ImGui.IsKeyPressed(ImGuiKey.Escape);
            if (add || no)
            {
                ImGui.CloseCurrentPopup();
                state.RomfsOffer.Answer(add);
            }

            ImGui.EndPopup();
        }

        ImGui.PopStyleVar();
    }
}
