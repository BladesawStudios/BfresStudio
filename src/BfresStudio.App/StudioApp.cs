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
/// Each frame updates ImGui, lets the shell lay out and draw the interface (which renders the viewport into its own image), then clears the window and has ImGui draw. The window is
/// created on an OpenGL 4.5 core context with vertical sync. Everything is released when the window closes.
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
    private ShadedView _shaded = null!;

    public void Run()
    {
        WindowOptions options = WindowOptions.Default with
        {
            Size = new Vector2D<int>(1600, 900),
            Title = "BfresStudio",
            VSync = true,
            API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(4, 5)),
            PreferredDepthBufferBits = 24,
        };
        _window = Window.Create(options);
        _window.Load += Load;
        _window.Render += Render;
        _window.FileDrop += paths => OpenFile(paths.FirstOrDefault());
        _window.Closing += Close;
        _window.Run();
        _window.Dispose();
    }

    private void Load()
    {
        _state.CustomTitleBar = CustomTitleBar.Install(_window, _state);
        _state.WindowCommandRequested += command =>
        {
            switch (command)
            {
                case WindowCommand.Minimize: _window.WindowState = WindowState.Minimized; break;
                case WindowCommand.ToggleMaximize: _window.WindowState = _window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; break;
                default: _window.Close(); break;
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
        _shell = new StudioShell(_state, _renderer, _gl.GetStringS(StringName.Renderer));

        SettingsStore.Load(_state.Settings, SettingsStore.DefaultPath);
        _shaded = new ShadedView(_gl, _state.Settings, _state.ShadedLook);
        _state.Shaded = _shaded;
        _state.BrowseRomfsRequested += PickRomfs;
        _state.Settings.Changed += () =>
        {
            if (!SettingsStore.Save(_state.Settings, SettingsStore.DefaultPath)) _state.Message = "Could not save the preferences.";
        };
        _state.DocumentChanged += () => _renderer.SetDocument(_state.Document);
        _state.DocumentEdited += geometry => _renderer.Edited(_state.Document, geometry);
        _state.OpenRequested += PickFile;
        _state.AddTextureRequested += AddTexture;
        _state.DocumentChanged += StartCatalogue;
        if (startupMode is { } mode) _state.Viewport.Mode = mode;
        if (startupFile is not null) OpenFile(startupFile);
    }

    // The dialog blocks until it closes; the frame loop resumes afterwards.
    private void PickFile()
    {
        DialogResult result = Dialog.FileOpen("bfres,zs", _state.Document is null ? null : Path.GetDirectoryName(_state.Document.Path));
        if (result.IsOk) OpenFile(result.Path);
    }

    // Asks for a picture, decides how the game would store it from its name, size and pixels, and adds it to the file as one edit.
    private void AddTexture()
    {
        if (_state.Document is not { Editor: not null } document) return;
        DialogResult result = Dialog.FileOpen("png,jpg,jpeg,tga,bmp", Path.GetDirectoryName(document.Path));
        if (!result.IsOk) return;
        try
        {
            LoadedPicture picture = TextureBaker.Read(result.Path);
            string name = Path.GetFileNameWithoutExtension(result.Path);
            if (_state.Game is not { } game)
            {
                _state.Message = "The game of this file is not known; pick one under General > File > Game Profile.";
                return;
            }

            TexturePlan plan = TextureRules.Plan(game, name, picture.Width, picture.Height, PictureTraitsReader.Measure(picture.Rgba, picture.Width, picture.Height), _state.HighQualityTextures ? TextureQuality.High : TextureQuality.Game);
            _state.Edit(new AddTexture(name, picture.Width, picture.Height, picture.Rgba, plan));
            if (_state.Message is null) _state.Message = $"Added {name} as {plan.Target} {plan.Width}x{plan.Height} ({plan.Why}).";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            _state.Message = e.Message;
        }
    }

    // The game's materials are read once per romfs on a worker thread and kept in a file; until they are there the Add Material window says so.
    private string? _catalogueRomfs;

    private void StartCatalogue()
    {
        if (_state.Document is not { } document) return;
        string? romfs = ModelFiles.FindRomfs(document.Path) ?? _state.Settings.RomfsPaths.FirstOrDefault(ModelFiles.HasDictionaries);
        if (romfs is null || romfs == _catalogueRomfs) return;
        _catalogueRomfs = romfs;
        _state.Catalogue = MaterialCatalogueBuilder.LoadSaved(romfs);
        if (_state.Catalogue is not null) return;
        _state.CatalogueStatus = "Reading the game's materials...";
        Task.Run(() =>
        {
            try
            {
                using BfShaderSharp.Assets.RomfsFiles files = new(romfs);
                MaterialCatalogue built = MaterialCatalogueBuilder.Build(romfs, files.ExternalNames(), new Progress<string>(text => _state.CatalogueStatus = text));
                if (built.Kinds.Count > 0) MaterialCatalogueBuilder.Save(romfs, built);
                _state.Catalogue = built;
                _state.CatalogueStatus = built.Kinds.Count == 0 ? "No model files were found in this romfs." : null;
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
            {
                _state.CatalogueStatus = $"The game's materials could not be read: {e.Message}";
            }
        });
    }

    private void PickRomfs()
    {
        DialogResult result = Dialog.FolderPicker(_state.Settings.RomfsPaths.FirstOrDefault(Directory.Exists));
        if (!result.IsOk) return;
        if (ModelFiles.HasDictionaries(result.Path)) _state.Settings.AddRomfsPath(result.Path);
        else _state.Message = "That folder has no Pack/ZsDic.pack.zs: pick the game's romfs folder.";
    }

    private void OpenFile(string? path)
    {
        if (path is null) return;
        try
        {
            _state.Open(BfresImporter.Load(path, _state.Settings.RomfsPaths));
            _state.Message = $"Opened {Path.GetFileName(path)}";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _state.Message = e.Message;
        }

        // Whether or not the file opened, a game folder above it is offered as a romfs path the user may not have added yet.
        if (ModelFiles.FindRomfs(path) is { } romfs) _state.OfferRomfsPath(romfs);
    }

    // Like Blender, the pointer disappears while a drag moves the camera and comes back where it was; disabled mode also keeps the drag going past the screen's edge.
    private void HidePointerWhileDragging()
    {
        if (_input.Mice.Count == 0) return;
        ICursor cursor = _input.Mice[0].Cursor;
        CursorMode wanted = _state.CameraDragging ? CursorMode.Disabled : CursorMode.Normal;
        if (cursor.CursorMode != wanted) cursor.CursorMode = wanted;
    }

    private void Render(double delta)
    {
        _imgui.Update((float)delta);
        _state.WindowMaximized = _window.WindowState == WindowState.Maximized;
        if (_shell.Draw(ImGui.GetIO().DisplaySize)) _window.Close();
        HidePointerWhileDragging();

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _gl.Viewport(0, 0, (uint)_window.FramebufferSize.X, (uint)_window.FramebufferSize.Y);
        Vector4 gap = Theme.Gap;
        _gl.ClearColor(gap.X, gap.Y, gap.Z, 1f);
        _gl.Clear(ClearBufferMask.ColorBufferBit);
        _imgui.Render();
    }

    // The window goes at once and the process ends without releasing the GPU objects one by one: the game renderer holds thousands of them, tearing them down and letting the collector finalize them
    // took seconds, and the operating system and the driver reclaim all of it when the process exits. Preferences are saved as they change, so nothing is lost.
    private void Close()
    {
        _window.IsVisible = false;
        Environment.Exit(0);
    }
}
