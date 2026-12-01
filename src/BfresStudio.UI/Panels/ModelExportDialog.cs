using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The window where the user says what goes with a model into its glTF file: its textures' pictures and its animations.</summary>
/// <remarks>The animations are picked in the window once asked for. It starts with them asked for when a clip is playing, or when the window was opened to export animations.</remarks>
public sealed class ModelExportDialog(StudioState state)
{
    private readonly ClipPicker _clips = new(state);
    private readonly Dialog _window = new(Theme.ExportMinimum);
    private bool _animations, _textures = true;
    private int _model;

    public void Draw(System.Numerics.Vector2 window)
    {
        ModelExchange exchange = state.ModelExchange;
        if (!exchange.ExportOpen || state.Document is not { Models.Count: > 0 } document)
        {
            _window.Away();
            exchange.CloseExport();
            return;
        }

        if (!_window.IsOpen)
        {
            _model = state.Selection.Model;
            _clips.Reset();
            _animations = exchange.ExportAnimations || _clips.Any(document) && _clips.Picked.Length > 0;
        }

        bool listing = _animations && _clips.Any(document);
        if (!_window.Begin("Export Model", window, listing ? Theme.ExportDialog : Theme.ExportSummary))
        {
            exchange.CloseExport();
            return;
        }

        Options(document);
        if (listing) _clips.Draw(Theme.DialogButtonRow);
        else ImGui.Dummy(Theme.DialogGap);
        Footer(exchange, listing ? _clips.Picked : []);
        _window.End();
    }

    private void Options(ModelDocument document)
    {
        ModelCombo.Row(document, ref _model);
        ImGui.Checkbox("Include colour textures", ref _textures);
        if (!_clips.Any(document)) return;
        ImGui.Checkbox("Include animations", ref _animations);
        if (_animations) Note.Draw($"{document.FramesPerSecond:0} fps in Blender shows every frame.");
    }

    private void Footer(ModelExchange exchange, ClipReference[] clips)
    {
        string label = clips.Length == 0 ? "Export Model..." : $"Export with {Words.Count(clips.Length, "Animation")}...";
        if (ImGui.Button(label, Theme.DialogWideButton))
        {
            _window.Close();
            exchange.RequestExport(new ModelExportRequest(_model, _textures, clips));
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel", Theme.DialogButton))
        {
            _window.Close();
            exchange.CloseExport();
        }
    }
}
