using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The question asked before the detail levels of a model's objects are made again: how many each gets.</summary>
/// <remarks>It starts at the number the model's objects usually have. Making them again is one edit, so one undo takes it back.</remarks>
public sealed class LevelsDialog(StudioState state)
{
    private readonly Dialog _window = new();
    private int? _model;
    private int _count;

    public void Draw(Vector2 window)
    {
        if (state.ModelExchange.LevelsModel is not { } index || state.Document is not { Editor: not null } document || index >= document.Models.Count)
        {
            _window.Away();
            state.ModelExchange.CloseLevels();
            _model = null;
            return;
        }

        ModelData model = document.Models[index];
        if (_model != index)
        {
            _model = index;
            _count = Math.Min(DetailLevels.Usual(model).Count, DetailLevels.MostLevels);
        }

        if (!_window.Begin("Regenerate Detail Levels", window, Theme.QuestionDialog))
        {
            state.ModelExchange.CloseLevels();
            return;
        }

        ImGui.TextWrapped($"Makes the lower detail levels of every object in {model.Name} again from its top level. Objects that cannot have them remade are left as they are.");
        ImGui.Dummy(Theme.DialogGap);
        string[] names = [.. Enumerable.Range(0, DetailLevels.MostLevels + 1).Select(n => n == 0 ? "None" : n.ToString())];
        Props.Row("Detail Levels", Theme.DialogLabelWidth);
        ImGui.SetNextItemWidth(Theme.ShortFieldWidth);
        ImGui.Combo("##levels", ref _count, names, names.Length);
        ImGui.Dummy(Theme.DialogGap);
        bool apply = false, cancel = false;
        if (ImGui.Button("Regenerate", Theme.DialogButton + new Vector2(30, 0))) apply = true;
        ImGui.SameLine();
        if (ImGui.Button("Cancel", Theme.DialogButton)) cancel = true;
        if (apply || cancel) _window.Close();
        _window.End();
        if (apply || cancel) state.ModelExchange.CloseLevels();
        if (apply) state.Edit(new RegenerateLevels(index, _count));
    }
}
