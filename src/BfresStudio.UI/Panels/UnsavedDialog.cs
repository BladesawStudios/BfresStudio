using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The question shown when something that would replace the open file (closing, opening another) is asked for while it has unsaved changes.</summary>
/// <remarks>A modal popup, so nothing underneath reacts until it is answered. Escape cancels. Saving carries on with what was asked once the file is written; if the write fails, nothing is lost and nothing continues.</remarks>
public sealed class UnsavedDialog(StudioState state)
{
    private const string Title = "Unsaved Changes";
    private bool _opened;

    public void Draw(Vector2 window)
    {
        if (state.PendingAfterUnsaved is null)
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
        ImGui.SetNextWindowSize(new Vector2(MathF.Min(460f, window.X - 40f), 0f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(16, 14));
        if (ImGui.BeginPopupModal(Title, ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings))
        {
            ImGui.TextWrapped($"{state.Document?.Name ?? "The file"} has changes that are not saved.");
            ImGui.Dummy(new Vector2(0, 8));
            UnsavedAnswer? answer = null;
            if (ImGui.Button("Save", new Vector2(110, 0))) answer = UnsavedAnswer.Save;
            ImGui.SameLine();
            if (ImGui.Button("Discard", new Vector2(110, 0))) answer = UnsavedAnswer.Discard;
            ImGui.SameLine();
            if (ImGui.Button("Cancel", new Vector2(110, 0)) || ImGui.IsKeyPressed(ImGuiKey.Escape)) answer = UnsavedAnswer.Cancel;
            if (answer is { } chosen)
            {
                ImGui.CloseCurrentPopup();
                state.AnswerUnsaved(chosen);
            }

            ImGui.EndPopup();
        }

        ImGui.PopStyleVar();
    }
}
