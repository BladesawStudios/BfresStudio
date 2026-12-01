using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window where the user says what goes with a model into its glTF file: its textures' pictures and its animations.</summary>
/// <remarks>The animations are picked in the window once asked for. It starts with them asked for when a clip is playing, or when the window was opened to export animations.</remarks>
public sealed class ModelExportDialog(StudioState state)
{
    private const string Title = "Export Model";

    private readonly ClipPicker _clips = new(state);
    private bool _opened, _animations, _textures = true;
    private int _model;

    public void Draw(System.Numerics.Vector2 window)
    {
        ModelExchange exchange = state.ModelExchange;
        if (!exchange.ExportOpen || state.Document is not { Models.Count: > 0 } document)
        {
            _opened = false;
            exchange.CloseExport();
            return;
        }

        if (!_opened)
        {
            _model = state.Selection.Model;
            _clips.Reset();
            _animations = exchange.ExportAnimations || _clips.Any(document) && _clips.Picked.Length > 0;
        }

        bool listing = _animations && _clips.Any(document);
        if (!Modal.Begin(Title, ref _opened, window, listing ? Theme.ExportDialog : Theme.ExportDialog with { Y = 0f }))
        {
            exchange.CloseExport();
            return;
        }

        Options(document);
        if (listing) _clips.Draw(Theme.DialogButtonRow);
        else ImGui.Dummy(Theme.DialogGap);
        Footer(exchange, listing ? _clips.Picked : []);
        Modal.End();
    }

    private void Options(ModelDocument document)
    {
        ImGui.TextWrapped("Writes the model as one GLB file, Y up and in metres, which Blender opens as it is.");
        ImGui.Dummy(Theme.DialogGap);
        ModelCombo.Draw(document, ref _model);
        ImGui.Checkbox("With pictures of the colour textures", ref _textures);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Each material's colour texture, inside the GLB.");
        if (!_clips.Any(document)) return;
        ImGui.Checkbox("With animations", ref _animations);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Writes the ticked clips into the same file.");
        if (_animations) ImGui.TextWrapped($"Any frame rate in Blender keeps the timing; {document.FramesPerSecond:0} frames a second shows every frame.");
    }

    private void Footer(ModelExchange exchange, ClipReference[] clips)
    {
        string label = clips.Length == 0 ? "Export Model..." : $"Export with {clips.Length} Animation{(clips.Length == 1 ? "" : "s")}...";
        if (ImGui.Button(label, Theme.DialogWideButton))
        {
            ImGui.CloseCurrentPopup();
            exchange.RequestExport(new ModelExportRequest(_model, _textures, clips));
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel", Theme.DialogButton) || ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            ImGui.CloseCurrentPopup();
            exchange.CloseExport();
        }
    }
}
