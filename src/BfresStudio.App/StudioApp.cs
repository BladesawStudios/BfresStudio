using System.Numerics;
using BfresStudio.Import;
using BfresStudio.Rendering;
using BfresStudio.Shaded;
using BfresStudio.UI;
using ImGuiNET;
using NativeFileDialogSharp;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.OpenGL.Extensions.ImGui;
using Silk.NET.Windowing;

namespace BfresStudio;

/// <summary>The application: creates the window and the OpenGL context, starts ImGui and runs the frame loop.</summary>
/// <remarks>
/// Each frame advances <see cref="ModelOpener"/>, updates ImGui, draws the shell and renders. The window needs <see cref="GraphicsRequirement"/>'s core context, with vsync, and the user is told if
/// there is none. Closing asks about unsaved changes first.
/// </remarks>
internal sealed unsafe class StudioApp(string? startupFile, RenderMode? startupMode)
{
    private readonly StudioState _state = new();
    private IWindow _window = null!;
    private GL _gl = null!;
    private IInputContext _input = null!;
    private ImGuiController _imgui = null!;
    private GuiScaling _scaling = null!;
    private ViewportRenderer _renderer = null!;
    private StudioShell _shell = null!;
    private GameShadedView _shaded = null!;
    private ModelOpener _opener = null!;
    private AnimationLoader _animations = null!;
    private BackgroundJob _exchange = null!;
    private UpdateSession _updates = null!;
    private WindowPlacement? _normal;
    private bool _opened; // true once there is a window with its context

    public void Run()
    {
        WindowOptions options = WindowOptions.Default with
        {
            IsVisible = false,
            Size = new Vector2D<int>(1600, 900),
            Title = "BfresStudio",
            VSync = true,
            API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(GraphicsRequirement.Major, GraphicsRequirement.Minor)),
            PreferredDepthBufferBits = 24,
        };
        SettingsStore.Load(_state.Settings, SettingsStore.DefaultPath);
        _window = Window.Create(options);
        _window.Load += Load;
        _window.Render += Render;
        _window.FileDrop += paths =>
        {
            if (paths.Length > 0) new DroppedFiles(_state, _opener).Take(paths[0]);
        };
        // Alt+F4 and the taskbar's close are refused; Quit ends the process once nothing is left to ask.
        _window.Closing += () =>
        {
            _window.IsClosing = false;
            Quit();
        };
        try
        {
            _window.Run();
        }
        catch (Exception e) when (!_opened)
        {
            SystemMessage.Show(GraphicsRequirement.StartupTitle, GraphicsRequirement.StartupMessage(e.Message));
            throw;
        }

        _window.Dispose();
    }

    private void Load()
    {
        _opened = true;
        AppIdentity.ApplyTo(_window);
        _state.Window.CustomTitleBar = CustomTitleBar.Install(_window, _state);
        _state.Window.CommandRequested += command =>
        {
            switch (command)
            {
                case WindowCommand.Minimize: _window.WindowState = WindowState.Minimized; break;
                case WindowCommand.ToggleMaximize: _window.WindowState = _window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; break;
                default: Quit(); break;
            }
        };
        _gl = _window.CreateOpenGL();
        _input = _window.CreateInput();
        _scaling = new GuiScaling(_window, _state);
        _scaling.Remember();
        _imgui = new ImGuiController(_gl, ScaledView.Wrap(_window), ScaledInput.Wrap(_input), null, () =>
        {
            // No imgui.ini, as the shell places every area.
            ImGui.GetIO().NativePtr->IniFilename = null;
            Fonts.Load(_scaling.RasterScale, _state.Settings.TextSize);
        });
        ModifierKeys.Follow(_input.Keyboards[0]);
        Theme.Apply();
        _renderer = new ViewportRenderer(_gl);
        _animations = new AnimationLoader(_state);
        _opener = new ModelOpener(_state, _renderer, _animations);
        _shell = new StudioShell(_state, _renderer, _gl.GetStringS(StringName.Renderer));

        _shaded = new GameShadedView(_state.Settings, _state.ShadedLook, new SharedContexts(_window, _gl));
        _state.Shaded = _shaded;
        _state.Shaders = new GameShaders(() => _state.Settings.RomfsPaths);
        _state.BrowseRomfsRequested += PickRomfs;
        _state.Viewport.Background = _state.Settings.ViewportBackground;
        _state.Settings.Changed += () =>
        {
            _state.Viewport.Background = _state.Settings.ViewportBackground;
            if (!SettingsStore.Save(_state.Settings, SettingsStore.DefaultPath)) _state.Message = "Could not save the preferences.";
        };
        _state.DocumentChanged += () => _renderer.SetDocument(_state.Document, _state.Visibility.ViewHiddenBones);
        _state.Visibility.ViewChanged += () => _renderer.Edited(_state.Document, false, _state.Visibility.ViewHiddenBones);
        _state.DocumentEdited += geometry => _renderer.Edited(_state.Document, geometry, _state.Visibility.ViewHiddenBones);
        _state.OpenRequested += PickFile;
        _state.OpenPathRequested += _opener.Start;
        if (_state.Settings is { LeftWidth: > 0f, RightWidth: > 0f } sides) _shell.SideWidths = (sides.LeftWidth, sides.RightWidth);
        if (WindowRestore.Placement(_state.Settings.Window) is { } placed)
        {
            _window.Size = new Vector2D<int>(placed.Width, placed.Height);
            if (WindowRestore.OnScreen(placed)) _window.Position = new Vector2D<int>(placed.X, placed.Y);
            if (placed.Maximized) _window.WindowState = WindowState.Maximized;
        }

        ModFolder mods = new(_state);
        WriteFiles(mods);
        _state.DocumentChanged += new CatalogueReader(_state).Follow;
        _state.DocumentChanged += new AnimationListReader(_state).Follow;
        _state.Animations.ClipRequested += _animations.Play;
        _state.Animations.OpenFileRequested += PickAnimations;
        ExchangeFiles(mods);
        _updates = new UpdateSession(_state, Exit);
        _updates.Start();
        if (startupMode is { } mode) _state.Viewport.Mode = mode;
        if (startupFile is not null) _opener.Start(startupFile);
        else if (_state.Settings.ReopenLast) _opener.StartMany(_state.Settings.LastSession.Where(File.Exists));
        _window.IsVisible = true;
    }

    private void WriteFiles(ModFolder mods)
    {
        ModelSaving saving = new(_state, mods);
        _state.SaveRequested += saving.Save;
        _state.SaveAsRequested += saving.SaveAs;
        TextureAdding textures = new(_state);
        _state.AddTextureRequested += textures.AddPictures;
        _state.AddGameTexturesRequested += textures.AddGameFiles;
        _state.AddLayeredRequested += new LayeredAdding(_state).Add;
        _state.ReplaceTextureRequested += textures.Replace;
        _state.ExportImagesRequested += new ImageExporting(_state, mods).Export;
    }

    private void ExchangeFiles(ModFolder mods)
    {
        _exchange = new BackgroundJob(_state);
        _state.ModelExchange.ExportRequested += new ModelExporting(_state, _exchange).Export;
        _state.ModelExchange.ImportRequested += new ModelImporting(_state).Open;
        _state.DocumentChanged += _state.ModelExchange.Close;
        AnimationImporting importing = new(_state, _exchange, _animations, mods);
        _state.Animations.Exchange.ImportRequested += importing.Read;
        _state.Animations.Exchange.ImportAccepted += importing.Place;
        _state.DocumentChanged += _state.Animations.Exchange.Close;
    }

    // The dialog blocks the frame loop until it closes.
    private void PickFile()
    {
        DialogResult result = Dialog.FileOpen("bfres,sbfres,zs,mc", _state.Document is null ? null : Path.GetDirectoryName(_state.Document.Path));
        if (result.IsOk) _opener.Start(result.Path);
    }

    private void PickAnimations()
    {
        DialogResult result = Dialog.FileOpenMultiple("bfres,sbfres,zs", _state.Document is null ? null : Path.GetDirectoryName(_state.Document.Path));
        if (!result.IsOk) return;
        foreach (string path in result.Paths) _animations.Add(path);
    }

    private void PickRomfs()
    {
        DialogResult result = Dialog.FolderPicker(_state.Settings.RomfsPaths.FirstOrDefault(Directory.Exists));
        if (!result.IsOk) return;
        if (GameFolders.Is(result.Path)) _state.Settings.AddRomfsPath(result.Path);
        else _state.Message = "That is not a game's romfs folder: pick the one with the whole Pack and System folders.";
    }

    // As in Blender, the pointer hides during a camera drag, which also lets the drag run past the screen edge.
    private void HidePointerWhileDragging()
    {
        if (_input.Mice.Count == 0) return;
        ICursor cursor = _input.Mice[0].Cursor;
        CursorMode wanted = _state.Window.CameraDragging ? CursorMode.Disabled : CursorMode.Normal;
        if (cursor.CursorMode != wanted) cursor.CursorMode = wanted;
    }

    private void Render(double delta)
    {
        _opener.Advance();
        _animations.Advance();
        _exchange.Advance();
        _updates.Advance();
        // A stall, such as a dialog, advances the clip by one slow frame at most.
        Remember();
        _state.Animations.Playback.Advance(Math.Min((float)delta, 0.1f), _state.Document?.FramesPerSecond ?? Playback.FramesPerSecond);
        _scaling.Apply(_imgui);
        _imgui.Update((float)delta);
        _scaling.Enforce();
        _state.Window.Maximized = _window.WindowState == WindowState.Maximized;
        if (_shell.Draw(ImGui.GetIO().DisplaySize)) Quit();
        HidePointerWhileDragging();
        if (_input.Mice.Count > 0) PointerCursor.Show(_input.Mice[0].Cursor, _state.Window.Pointer);

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.Viewport(0, 0, (uint)_window.FramebufferSize.X, (uint)_window.FramebufferSize.Y);
        Vector4 gap = Theme.Gap;
        _gl.ClearColor(gap.X, gap.Y, gap.Z, 1f);
        _gl.Clear(ClearBufferMask.ColorBufferBit);
        _imgui.Render();
    }

    // A minimised window is restored so the unsaved changes question shows.
    private void Quit()
    {
        if (_state.Tabs.AnyDirty)
        {
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Focus();
        }

        _state.Unsaved.GuardAll(Exit);
    }

    // Ends without freeing GPU objects: the game renderers hold thousands and the OS reclaims them. Render threads stop first, so none dies inside the driver.
    // The restored window is the size it had when not maximised.
    private void Remember()
    {
        if (_window.WindowState == WindowState.Normal) _normal = new WindowPlacement(_window.Position.X, _window.Position.Y, _window.Size.X, _window.Size.Y, false);
    }

    private void Exit()
    {
        _state.Settings.Window = _normal is { } normal ? normal with { Maximized = _window.WindowState == WindowState.Maximized } : _state.Settings.Window;
        (_state.Settings.LeftWidth, _state.Settings.RightWidth) = _shell.SideWidths;
        _state.Settings.SetSession(_state.Tabs.All.Select(t => t.Path));
        _window.IsVisible = false;
        _shaded.Dispose();
        Environment.Exit(0);
    }
}
