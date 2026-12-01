using System.Numerics;
using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window where the objects of a picked glTF file are seen next to the model they would join or replace, chosen, given materials and bound to the model.</summary>
/// <remarks>
/// The settings are at the right, and the pictures and the list of meshes under them take the rest, with the buttons below both. The pictures take the height the list leaves, and the list as much as its rows need,
/// up to a share of the window. A file that does not read has what was wrong with it in their place. Nothing touches the model until Import, which is one edit, so one undo takes it all back.
/// </remarks>
public sealed class ModelImportDialog(StudioState state, ViewportRenderer renderer) : IDisposable
{
    private readonly ModelImportPreview _preview = new(renderer);
    private readonly Dialog _window = new(Theme.ModelImportMinimum, Vector2.Zero);
    private ModelImportChoices? _choices;

    public void Dispose() => _preview.Dispose();

    public void Draw(Vector2 window)
    {
        ModelExchange exchange = state.ModelExchange;
        if (exchange.Pending is not { } source || state.Document is not { Models.Count: > 0 } document)
        {
            _window.Away();
            exchange.Pending = null;
            _choices = null;
            return;
        }

        if (!ReferenceEquals(_choices?.Source, source))
        {
            _choices = new ModelImportChoices(source, exchange.Adding, state.Selection.Model);
            _preview.Forget();
        }

        if (!_window.Begin("Import Model", window, Theme.ModelImportDialog))
        {
            exchange.Pending = null;
            return;
        }

        ModelImportChoices choices = _choices;
        Vector2 start = ImGui.GetCursorPos(), room = ImGui.GetContentRegionAvail() - new Vector2(0f, Theme.ImportFooter);
        // The settings come first, so the pictures and the list show what is chosen in this frame.
        ImGui.SetCursorPosX(start.X + room.X - Theme.ImportSidebar);
        Pane.Begin("settings", new Vector2(Theme.ImportSidebar, room.Y), Theme.TabBody, Theme.PagePadding);
        ModelImportSettings.Draw(document, choices);
        Pane.End();

        ModelData model = document.Models[choices.Model];
        ImGui.SetCursorPos(start);
        Pane.Begin("contents", new Vector2(room.X - Theme.ImportSidebar, room.Y), Vector4.Zero, Theme.DialogPadding);
        if (choices.Imported is { } imported)
        {
            float list = ModelImportMeshes.Height(imported.Meshes.Count, ImGui.GetContentRegionAvail().Y);
            _preview.Draw(document, choices, list);
            ModelImportMeshes.Draw(model, choices);
        }
        else if (choices.Error is { } error) Note.Draw(error, Theme.Bad);

        Pane.End();
        Footer(choices, model);
        _window.End();
    }

    // The buttons at the right under everything, with why there is nothing to import beside them.
    private void Footer(ModelImportChoices choices, ModelData model)
    {
        int picked = choices.Imported is null ? 0 : choices.Meshes.Length;
        bool rideable = model.Skeleton.Count > 0 || choices.Replace;
        bool same = picked > 0 && !choices.Changes(model);
        string? why = choices.Imported is null ? null : model.Materials.Count == 0 ? "Add a material first." : !rideable ? "The model has no bones."
            : !same ? null : Enumerable.Range(0, choices.Include.Length).Any(choices.Relit) ? "Only normals differ. Tick meshes to take them." : "Nothing changed.";

        float gap = ImGui.GetStyle().ItemSpacing.X, buttons = Theme.DialogWideButton.X + gap + Theme.DialogButton.X;
        Vector2 at = new(ImGui.GetWindowWidth() - Theme.DialogPadding.X - buttons, ImGui.GetCursorPosY() + (Theme.ImportFooter - ImGui.GetFrameHeight()) / 2f - ImGui.GetStyle().ItemSpacing.Y);
        if (why is not null)
        {
            ImGui.SetCursorPos(at - new Vector2(ImGui.CalcTextSize(why).X + gap * 2f, 0f));
            ImGui.AlignTextToFramePadding();
            GeneralPage.Dim(why);
        }

        if (choices.Imported is not null)
        {
            ImGui.SetCursorPos(at);
            ImGui.BeginDisabled(picked == 0 || why is not null);
            if (ImGui.Button($"Import {Words.Count(picked, "Object")}", Theme.DialogWideButton))
            {
                _window.Close();
                state.Edit(choices.Edit(model));
                state.ModelExchange.Pending = null;
            }

            ImGui.EndDisabled();
        }

        ImGui.SetCursorPos(at + new Vector2(Theme.DialogWideButton.X + gap, 0f));
        if (ImGui.Button("Cancel", Theme.DialogButton))
        {
            _window.Close();
            state.ModelExchange.Pending = null;
        }
    }
}
