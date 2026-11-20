using BfresStudio.Rendering;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The whole interface: places the areas for the window size and draws each one.</summary>
/// <remarks>
/// <see cref="Draw"/> runs once per frame between the controller's update and render and returns true when the user asked to quit. The shell owns the layout and the panels; the state and the
/// viewport renderer are handed in by the app.
/// </remarks>
public sealed class StudioShell
{
    private readonly ShellLayout _layout = new();
    private readonly StudioState _state;
    private readonly TopBar _topBar;
    private readonly StatusBar _statusBar;
    private readonly OutlinerPanel _outliner;
    private readonly InspectorPanel _inspector;
    private readonly ViewportPanel _viewport;
    private readonly SettingsWindow _settings;
    private readonly RomfsOfferDialog _offer;
    private readonly UnsavedDialog _unsaved;
    private readonly FbxDialogs _fbx;

    public StudioShell(StudioState state, ViewportRenderer renderer, string rendererName)
    {
        _state = state;
        _topBar = new TopBar(state, renderer.Logo.Handle);
        _statusBar = new StatusBar(state, rendererName);
        _outliner = new OutlinerPanel(state);
        _inspector = new InspectorPanel(state, renderer);
        _viewport = new ViewportPanel(state, renderer);
        _settings = new SettingsWindow(state);
        _offer = new RomfsOfferDialog(state);
        _unsaved = new UnsavedDialog(state);
        _fbx = new FbxDialogs(state, renderer);
    }

    public bool Draw(System.Numerics.Vector2 window)
    {
        _layout.Place(window);
        Shortcuts();
        bool quit = _topBar.Draw(_layout.TopBar);
        _outliner.Draw(_layout.Left);
        _viewport.Draw(_layout.Viewport);
        _inspector.Draw(_layout.Right);
        _statusBar.Draw(_layout.StatusBar);
        _settings.Draw(window);
        _offer.Draw(window);
        _unsaved.Draw(window);
        _fbx.Draw(window);
        return quit;
    }

    // The shortcuts work anywhere except while a text field has the keyboard, and not under a window that asks something.
    private void Shortcuts()
    {
        var io = ImGui.GetIO();
        if (io.WantTextInput || _state.SettingsOpen || _state.RomfsOffer is not null || _state.PendingAfterUnsaved is not null) return;
        if (ImGui.IsKeyPressed(ImGuiKey.Delete, false)) DeleteSelection.Run(_state);
        if (!io.KeyCtrl) return;
        if (ImGui.IsKeyPressed(ImGuiKey.O, false)) _state.RequestOpen();
        if (ImGui.IsKeyPressed(ImGuiKey.Comma, false)) _state.SettingsOpen = true;
        if (ImGui.IsKeyPressed(ImGuiKey.S, false)) { if (io.KeyShift) _state.RequestSaveAs(); else _state.RequestSave(); }
        if (ImGui.IsKeyPressed(ImGuiKey.Z, true)) { if (io.KeyShift) _state.Redo(); else _state.Undo(); }
        if (ImGui.IsKeyPressed(ImGuiKey.Y, true)) _state.Redo();
    }
}
