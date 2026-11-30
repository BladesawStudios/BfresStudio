using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A window in the middle of the screen that takes all input until it is answered.</summary>
/// <remarks>
/// <see cref="Begin"/> is called each frame the window is wanted and gives true while there is content to draw, which <see cref="End"/> then closes. It gives false once the user has shut the window, with
/// Escape for one, after which it should no longer be wanted.
/// </remarks>
internal static class Modal
{
    // opened is the caller's, set false in any frame the window is not wanted. A height of 0 fits the content.
    public static bool Begin(string title, ref bool opened, Vector2 window, Vector2 size)
    {
        if (!opened)
        {
            ImGui.OpenPopup(title);
            opened = true;
        }

        ImGui.SetNextWindowPos(window / 2f, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        ImGui.SetNextWindowSize(new Vector2(MathF.Min(size.X, window.X - 40f), size.Y <= 0f ? 0f : MathF.Min(size.Y, window.Y - 40f)));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Theme.DialogPadding);
        if (ImGui.BeginPopupModal(title, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings)) return true;
        ImGui.PopStyleVar();
        return false;
    }

    public static void End()
    {
        ImGui.EndPopup();
        ImGui.PopStyleVar();
    }
}
