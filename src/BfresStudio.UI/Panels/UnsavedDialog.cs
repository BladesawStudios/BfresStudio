using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The question shown when something that would replace the open file (closing, opening another) is asked for while it has unsaved changes.</summary>
/// <remarks>A <see cref="Dialog"/>, so nothing underneath reacts until it is answered. Shutting it cancels. Saving carries on with what was asked once the file is written; if the write fails, nothing is lost and nothing continues.</remarks>
public sealed class UnsavedDialog(StudioState state)
{
    private readonly Dialog _window = new();

    public void Draw(Vector2 window)
    {
        if (state.Unsaved.Pending is null)
        {
            _window.Away();
            return;
        }

        if (!_window.Begin("Unsaved Changes", window, Theme.QuestionDialog))
        {
            state.Unsaved.Answer(UnsavedAnswer.Cancel);
            return;
        }

        ImGui.TextWrapped($"{state.Document?.Name ?? "The file"} has changes that are not saved.");
        ImGui.Dummy(Theme.DialogGap);
        UnsavedAnswer? answer = null;
        if (ImGui.Button("Save", Theme.DialogButton)) answer = UnsavedAnswer.Save;
        ImGui.SameLine();
        if (ImGui.Button("Discard", Theme.DialogButton)) answer = UnsavedAnswer.Discard;
        ImGui.SameLine();
        if (ImGui.Button("Cancel", Theme.DialogButton)) answer = UnsavedAnswer.Cancel;
        if (answer is not null) _window.Close();
        _window.End();
        // Answered once the window is done with, since the answer may ask something of its own.
        if (answer is { } chosen) state.Unsaved.Answer(chosen);
    }
}
