using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The question shown when a game's romfs folder is found above an opened file: add it to the romfs paths or not.</summary>
/// <remarks>A <see cref="Dialog"/>, so nothing underneath reacts until it is answered. Shutting it means not now; a no is remembered for the session by the state so the same folder is not asked again. While something the user asked for waits on a window of its own it stays away, and comes back afterwards.</remarks>
public sealed class RomfsOfferDialog(StudioState state)
{
    private readonly Dialog _window = new();

    // free: nothing the user asked for waits on a window.
    public void Draw(Vector2 window, bool free)
    {
        if (state.RomfsOffer.Folder is not { } folder || !free)
        {
            _window.Away();
            return;
        }

        if (!_window.Begin("Add Romfs Path", window, Theme.OfferDialog))
        {
            state.RomfsOffer.Answer(false);
            return;
        }

        ImGui.TextWrapped("Romfs found above this file:");
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextBright);
        ImGui.TextWrapped(folder);
        ImGui.PopStyleColor();
        ImGui.Dummy(Theme.DialogGap);
        ImGui.TextWrapped("Add it to your romfs paths?");
        ImGui.Dummy(Theme.DialogGap);
        bool add = ImGui.Button("Add", Theme.DialogButton);
        ImGui.SameLine();
        bool no = ImGui.Button("Not Now", Theme.DialogButton);
        if (add || no) _window.Close();
        _window.End();
        if (add || no) state.RomfsOffer.Answer(add);
    }
}
