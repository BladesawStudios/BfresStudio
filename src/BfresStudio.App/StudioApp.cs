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
/// Each frame carries on a file that is being opened (<see cref="ModelOpener"/>), updates ImGui, lets the shell lay out and draw the interface (which renders the viewport into its own image), then clears the window and has ImGui draw.
/// The window is created on a core context of <see cref="GraphicsRequirement"/> with vertical sync, and the user is told when there is none to be had. However the window is asked to close, unsaved changes are asked about first; the process then ends, which releases everything.
/// </remarks>
internal sealed unsafe class StudioApp(string? startupFile, RenderMode? startupMode)
{
    private readonly StudioState _state = new();
    private IWindow _window = null!;
    private GL _gl = null!;
    private IInputContext _input = null!;
    private ImGuiController _imgui = null!;
    private ViewportRenderer _renderer = null!;
    private StudioShell _shell = null!;
    private GameShadedView _shaded = null!;
    private ModelOpener _opener = null!;
    private AnimationLoader _animations = null!;
    private BackgroundJob _exchange = null!;
    private UpdateSession _updates = null!;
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
        _window = Window.Create(options);
        _window.Load += Load;
        _window.Render += Render;
        _window.FileDrop += paths =>
        {
            if (paths.Length > 0) new DroppedFiles(_state, _opener).Take(paths[0]);
        };
        // The system's close (Alt+F4, the taskbar) is refused here, and Quit ends the process once there is nothing left to ask.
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
        float scale = _window.FramebufferSize.X / (float)Math.Max(_window.Size.X, 1);
        _imgui = new ImGuiController(_gl, _window, _input, null, () =>
        {
            // No imgui.ini: the shell places every area itself, so there is nothing to remember.
            ImGui.GetIO().NativePtr->IniFilename = null;
            Fonts.Load(scale);
        });
        Theme.Apply();
        _renderer = new ViewportRenderer(_gl);
        _animations = new AnimationLoader(_state);
        _opener = new ModelOpener(_state, _renderer, _animations);
        _shell = new StudioShell(_state, _renderer, _gl.GetStringS(StringName.Renderer));

        SettingsStore.Load(_state.Settings, SettingsStore.DefaultPath);
        _shaded = new GameShadedView(_state.Settings, _state.ShadedLook, new SharedContexts(_window, _gl));
        _state.Shaded = _shaded;
        _state.Shaders = new GameShaders(() => _state.Settings.RomfsPaths);
        _state.BrowseRomfsRequested += PickRomfs;
        _state.Settings.Changed += () =>
        {
            if (!SettingsStore.Save(_state.Settings, SettingsStore.DefaultPath)) _state.Message = "Could not save the preferences.";
        };
        _state.DocumentChanged += () => _renderer.SetDocument(_state.Document, _state.Visibility.ViewHiddenBones);
        _state.Visibility.ViewChanged += () => _renderer.Edited(_state.Document, false, _state.Visibility.ViewHiddenBones);
        _state.DocumentEdited += geometry => _renderer.Edited(_state.Document, geometry, _state.Visibility.ViewHiddenBones);
        _state.OpenRequested += PickFile;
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
        _window.IsVisible = true;
    }

    // The open file and its textures: saved, added to and written out as images.
    private void WriteFiles(ModFolder mods)
    {
        ModelSaving saving = new(_state, mods);
        _state.SaveRequested += saving.Save;
        _state.SaveAsRequested += saving.SaveAs;
        TextureAdding textures = new(_state);
        _state.AddTextureRequested += textures.AddPictures;
        _state.AddGameTexturesRequested += textures.AddGameFiles;
        _state.ReplaceTextureRequested += textures.Replace;
        _state.ExportImagesRequested += new ImageExporting(_state).Export;
    }

    // Models and animations that go out to other tools and come back.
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

    // The dialog blocks until it closes; the frame loop resumes afterwards.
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
        else _state.Message = "That folder has no Pack/ZsDic.pack.zs or Pack/Bootup.pack: pick the game's romfs folder.";
    }

    // Like Blender, the pointer disappears while a drag moves the camera and comes back where it was; disabled mode also keeps the drag going past the screen's edge.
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
        // A frame held up, by a dialog for one, moves the playing clip no further than a slow frame would.
        _state.Animations.Playback.Advance(Math.Min((float)delta, 0.1f), _state.Document?.FramesPerSecond ?? Playback.FramesPerSecond);
        _imgui.Update((float)delta);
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

    // Every way of closing comes here. A minimised window is brought back so that the question about unsaved changes can be seen.
    private void Quit()
    {
        if (_state.Dirty)
        {
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Focus();
        }

        _state.Unsaved.Guard(Exit);
    }

    // The window goes at once and the process ends without releasing the GPU objects one by one: the game renderers hold thousands of them, and the operating system and the driver reclaim all of it
    // when the process exits. The render threads are stopped first, so none is ended inside the driver. Preferences are saved as they change, so nothing is lost.
    private void Exit()
    {
        _window.IsVisible = false;
        _shaded.Dispose();
        Environment.Exit(0);
    }
}
