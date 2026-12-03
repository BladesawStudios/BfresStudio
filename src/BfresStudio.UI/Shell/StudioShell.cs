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
    private readonly TabStrip _tabs;
    private readonly StatusBar _statusBar;
    private readonly OutlinerPanel _outliner;
    private readonly InspectorPanel _inspector;
    private readonly ViewportPanel _viewport;
    private readonly TimelinePanel _timeline;
    private readonly SettingsWindow _settings;
    private readonly RomfsOfferDialog _offer;
    private readonly UnsavedDialog _unsaved;
    private readonly ModelImportDialog _modelImport;
    private readonly LevelsDialog _levels;
    private readonly ModelExportDialog _modelExport;
    private readonly AnimationImportDialog _animationImport;
    private readonly UpdateDialog _update;
    private readonly WhatsNewDialog _news;
    private readonly ShadedFailureReport _failures;
    private readonly ToastPanel _toast;
    // True to pick where, false to save in place, null when not asked.
    private bool? _saveAsNew;

    public StudioShell(StudioState state, ViewportRenderer renderer, string rendererName)
    {
        _state = state;
        // Pointer shapes let edges resize; ImGui disables that in a frame begun before it knows.
        ImGuiIOPtr io = ImGui.GetIO();
        io.BackendFlags |= ImGuiBackendFlags.HasMouseCursors;
        io.ConfigWindowsResizeFromEdges = true;
        _failures = new ShadedFailureReport(state, state.Notices, rendererName, ShadedLog.DefaultPath);
        _toast = new ToastPanel(state.Notices);
        _topBar = new TopBar(state, renderer.Logo.Handle);
        _tabs = new TabStrip(state);
        _statusBar = new StatusBar(state, rendererName);
        _outliner = new OutlinerPanel(state);
        _inspector = new InspectorPanel(state, renderer);
        _viewport = new ViewportPanel(state, renderer);
        _timeline = new TimelinePanel(state);
        _settings = new SettingsWindow(state);
        _offer = new RomfsOfferDialog(state);
        _unsaved = new UnsavedDialog(state);
        _modelImport = new ModelImportDialog(state, renderer);
        _levels = new LevelsDialog(state);
        _modelExport = new ModelExportDialog(state);
        _animationImport = new AnimationImportDialog(state);
        _update = new UpdateDialog(state);
        _news = new WhatsNewDialog(state);
    }

    public bool Draw(System.Numerics.Vector2 window)
    {
        bool tabs = TabStrip.Shown(_state);
        _layout.Place(window, HasTimeline ? _timeline.Height : null, tabs);
        Shortcuts();
        // Before the panels, so a disabled view isn't drawn again.
        _failures.Follow();
        bool quit = _topBar.Draw(_layout.TopBar);
        if (tabs) _tabs.Draw(_layout.Tabs);
        _outliner.Draw(_layout.Left);
        if (HasTimeline) _timeline.Draw(_layout.Timeline);
        _inspector.Draw(_layout.Right);
        // Drawn after the panels that change it, so changes show the same frame.
        _viewport.Draw(_layout.Viewport);
        _state.Draft.Settle(ImGui.IsAnyItemActive());
        Save();
        _statusBar.Draw(_layout.StatusBar);
        _toast.Draw(_layout.Viewport);
        // Preferences step aside while something else asks.
        _settings.Draw(window, !Questioned);
        // The romfs offer waits for the user's own requests.
        _offer.Draw(window, !Requested);
        _unsaved.Draw(window);
        _modelImport.Draw(window);
        _levels.Draw(window);
        _modelExport.Draw(window);
        _animationImport.Draw(window);
        // Update news waits for other windows, and an offer waits for the news.
        bool free = !Asking;
        _news.Draw(window, free);
        _update.Draw(window, free && _state.Updates.News is null);
        _state.Window.Pointer = Pointer();
        return quit;
    }

    // The widths of the side areas, for the app to keep between runs.
    public (float Left, float Right) SideWidths
    {
        get => (_layout.LeftWidth, _layout.RightWidth);
        set => (_layout.LeftWidth, _layout.RightWidth) = value;
    }

    private bool HasTimeline => _state.Animations.Playback.Clip is not null;

    private bool Requested => _state.Unsaved.Pending is not null || _state.Animations.Exchange.Pending is not null || _state.ModelExchange is { ExportOpen: true } or { Pending: not null };

    private bool Questioned => _state.RomfsOffer.Folder is not null || Requested;

    private bool Asking => _state.SettingsOpen || Questioned;

    private static PointerShape Pointer() => ImGui.GetMouseCursor() switch
    {
        ImGuiMouseCursor.TextInput => PointerShape.Text,
        ImGuiMouseCursor.Hand => PointerShape.Hand,
        ImGuiMouseCursor.ResizeAll => PointerShape.Move,
        ImGuiMouseCursor.ResizeEW => PointerShape.ResizeAcross,
        ImGuiMouseCursor.ResizeNS => PointerShape.ResizeUpDown,
        ImGuiMouseCursor.ResizeNESW => PointerShape.ResizeRisingDiagonal,
        ImGuiMouseCursor.ResizeNWSE => PointerShape.ResizeFallingDiagonal,
        ImGuiMouseCursor.NotAllowed => PointerShape.NotAllowed,
        _ => PointerShape.Arrow,
    };

    // Off while typing, except save, and under asking windows.
    private void Shortcuts()
    {
        var io = ImGui.GetIO();
        if (Asking || _state.Updates.Offer is not null || _state.Updates.News is not null) return;
        if (io.KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.S, false)) AskToSave(io.KeyShift);
        // The way back from a scale that is hard to use, so it works whatever is typed into.
        if (io.KeyCtrl && (ImGui.IsKeyPressed(ImGuiKey._0, false) || ImGui.IsKeyPressed(ImGuiKey.Keypad0, false))) _state.Settings.GuiScale = 0f;
        if (io.WantTextInput) return;
        if (ImGui.IsKeyPressed(ImGuiKey.Delete, false)) DeleteSelection.Run(_state);
        if (HasTimeline) PlaybackKeys(_state.Animations.Playback);
        if (!io.KeyCtrl) return;
        if (ImGui.IsKeyPressed(ImGuiKey.O, false)) _state.RequestOpen();
        if (ImGui.IsKeyPressed(ImGuiKey.W, false) && _state.Tabs.Current is { } closing) _state.RequestCloseTab(closing);
        if (ImGui.IsKeyPressed(ImGuiKey.Tab, true)) _state.ShowNext(io.KeyShift ? -1 : 1);
        if (ImGui.IsKeyPressed(ImGuiKey.Comma, false)) _state.SettingsOpen = true;
        if (ImGui.IsKeyPressed(ImGuiKey.Z, true)) { if (io.KeyShift) _state.Redo(); else _state.Undo(); }
        if (ImGui.IsKeyPressed(ImGuiKey.Y, true)) _state.Redo();
    }

    // Deactivate the control, so its value is an edit before the file is written.
    private void AskToSave(bool asNew)
    {
        if (ImGui.IsAnyItemActive()) ImGui.SetWindowFocus(null);
        _saveAsNew = asNew;
    }

    // After the controls, so their final edits are in.
    private void Save()
    {
        if (_saveAsNew is not { } asNew) return;
        _saveAsNew = null;
        if (asNew) _state.RequestSaveAs();
        else _state.RequestSave();
    }

    private static void PlaybackKeys(Playback playback)
    {
        if (ImGui.IsKeyPressed(ImGuiKey.Space, false)) playback.Toggle();
        if (ImGui.IsKeyPressed(ImGuiKey.LeftArrow, true)) playback.Step(-1);
        if (ImGui.IsKeyPressed(ImGuiKey.RightArrow, true)) playback.Step(1);
    }
}
