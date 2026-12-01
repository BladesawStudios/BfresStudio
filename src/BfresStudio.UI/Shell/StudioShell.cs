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
    private readonly TimelinePanel _timeline;
    private readonly SettingsWindow _settings;
    private readonly RomfsOfferDialog _offer;
    private readonly UnsavedDialog _unsaved;
    private readonly ModelImportDialog _modelImport;
    private readonly ModelExportDialog _modelExport;
    private readonly AnimationImportDialog _animationImport;
    private readonly UpdateDialog _update;
    private readonly WhatsNewDialog _news;
    private readonly ShadedFailureReport _failures;
    private readonly ToastPanel _toast;
    // A save asked for with the keys in this frame: true to pick where to, null when none was.
    private bool? _saveAsNew;

    public StudioShell(StudioState state, ViewportRenderer renderer, string rendererName)
    {
        _state = state;
        // The app shows the pointer's shape, which lets a window be resized by its edges. ImGui turns that off in a frame begun before it knows.
        ImGuiIOPtr io = ImGui.GetIO();
        io.BackendFlags |= ImGuiBackendFlags.HasMouseCursors;
        io.ConfigWindowsResizeFromEdges = true;
        _failures = new ShadedFailureReport(state, state.Notices, rendererName, ShadedLog.DefaultPath);
        _toast = new ToastPanel(state.Notices);
        _topBar = new TopBar(state, renderer.Logo.Handle);
        _statusBar = new StatusBar(state, rendererName);
        _outliner = new OutlinerPanel(state);
        _inspector = new InspectorPanel(state, renderer);
        _viewport = new ViewportPanel(state, renderer);
        _timeline = new TimelinePanel(state);
        _settings = new SettingsWindow(state);
        _offer = new RomfsOfferDialog(state);
        _unsaved = new UnsavedDialog(state);
        _modelImport = new ModelImportDialog(state, renderer);
        _modelExport = new ModelExportDialog(state);
        _animationImport = new AnimationImportDialog(state);
        _update = new UpdateDialog(state);
        _news = new WhatsNewDialog(state);
    }

    public bool Draw(System.Numerics.Vector2 window)
    {
        _layout.Place(window, HasTimeline ? _timeline.Height : null);
        Shortcuts();
        // Before the panels, so a view turned off is not drawn from again.
        _failures.Follow();
        bool quit = _topBar.Draw(_layout.TopBar);
        _outliner.Draw(_layout.Left);
        if (HasTimeline) _timeline.Draw(_layout.Timeline);
        _inspector.Draw(_layout.Right);
        // The viewport is drawn after the panels that change what it shows, so a change is asked for in the frame it is made.
        _viewport.Draw(_layout.Viewport);
        _state.Draft.Settle(ImGui.IsAnyItemActive());
        Save();
        _statusBar.Draw(_layout.StatusBar);
        _toast.Draw(_layout.Viewport);
        // The preferences stand aside while something else is asked, and come back afterwards.
        _settings.Draw(window, !Questioned);
        // The offer of a romfs path waits for what the user asked for.
        _offer.Draw(window, !Requested);
        _unsaved.Draw(window);
        _modelImport.Draw(window);
        _modelExport.Draw(window);
        _animationImport.Draw(window);
        // What the updater has to say waits until nothing else is asked, and an offer until the news is read.
        bool free = !Asking;
        _news.Draw(window, free);
        _update.Draw(window, free && _state.Updates.News is null);
        _state.Window.Pointer = Pointer();
        return quit;
    }

    private bool HasTimeline => _state.Animations.Playback.Clip is not null;

    // True while something the user asked for waits on a window of its own.
    private bool Requested => _state.Unsaved.Pending is not null || _state.Animations.Exchange.Pending is not null || _state.ModelExchange is { ExportOpen: true } or { Pending: not null };

    // True while a window that asks something is up.
    private bool Questioned => _state.RomfsOffer.Folder is not null || Requested;

    // True while a window that asks something, or the preferences, is up.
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

    // The shortcuts work anywhere except while a text field has the keyboard, saving aside, and not under a window that asks something.
    private void Shortcuts()
    {
        var io = ImGui.GetIO();
        if (Asking || _state.Updates.Offer is not null || _state.Updates.News is not null) return;
        if (io.KeyCtrl && ImGui.IsKeyPressed(ImGuiKey.S, false)) AskToSave(io.KeyShift);
        if (io.WantTextInput) return;
        if (ImGui.IsKeyPressed(ImGuiKey.Delete, false)) DeleteSelection.Run(_state);
        if (HasTimeline) PlaybackKeys(_state.Animations.Playback);
        if (!io.KeyCtrl) return;
        if (ImGui.IsKeyPressed(ImGuiKey.O, false)) _state.RequestOpen();
        if (ImGui.IsKeyPressed(ImGuiKey.Comma, false)) _state.SettingsOpen = true;
        if (ImGui.IsKeyPressed(ImGuiKey.Z, true)) { if (io.KeyShift) _state.Redo(); else _state.Undo(); }
        if (ImGui.IsKeyPressed(ImGuiKey.Y, true)) _state.Redo();
    }

    // The control in use is made to let go, so what was dragged or typed in it is an edit by the time the file is written.
    private void AskToSave(bool asNew)
    {
        if (ImGui.IsAnyItemActive()) ImGui.SetWindowFocus(null);
        _saveAsNew = asNew;
    }

    // Comes after the controls, and so after the edits they made on letting go.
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
