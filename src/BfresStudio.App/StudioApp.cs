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
/// The window is created on an OpenGL 4.5 core context with vertical sync. However the window is asked to close, unsaved changes are asked about first; the process then ends, which releases everything.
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
    private ModFolder _mods = null!;
    private BackgroundJob _exchange = null!;

    public void Run()
    {
        WindowOptions options = WindowOptions.Default with
        {
            IsVisible = false,
            Size = new Vector2D<int>(1600, 900),
            Title = "BfresStudio",
            VSync = true,
            API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(4, 5)),
            PreferredDepthBufferBits = 24,
        };
        _window = Window.Create(options);
        _window.Load += Load;
        _window.Render += Render;
        _window.FileDrop += paths =>
        {
            if (paths.Length == 0) return;
            // A glTF file brings animations to the open model; anything else is a file to open.
            if (Path.GetExtension(paths[0]).ToLowerInvariant() is ".glb" or ".gltf") _state.Animations.Exchange.RequestImport(paths[0]);
            else _opener.Start(paths[0]);
        };
        // The system's close (Alt+F4, the taskbar) is refused here, and Quit ends the process once there is nothing left to ask.
        _window.Closing += () =>
        {
            _window.IsClosing = false;
            Quit();
        };
        _window.Run();
        _window.Dispose();
    }

    private void Load()
    {
        AppIdentity.ApplyTo(_window);
        _state.CustomTitleBar = CustomTitleBar.Install(_window, _state);
        _state.WindowCommandRequested += command =>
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
        _state.BrowseRomfsRequested += PickRomfs;
        _state.Settings.Changed += () =>
        {
            if (!SettingsStore.Save(_state.Settings, SettingsStore.DefaultPath)) _state.Message = "Could not save the preferences.";
        };
        _state.DocumentChanged += () => _renderer.SetDocument(_state.Document, _state.ViewHiddenBones);
        _state.ViewVisibilityChanged += () => _renderer.Edited(_state.Document, false, _state.ViewHiddenBones);
        _state.DocumentEdited += geometry => _renderer.Edited(_state.Document, geometry, _state.ViewHiddenBones);
        _state.OpenRequested += PickFile;
        _state.AddTextureRequested += AddTextures;
        _state.AddGameTexturesRequested += AddGameTextures;
        _state.SaveRequested += () => Save(null);
        _state.SaveAsRequested += SaveAs;
        _state.ExportImagesRequested += ExportImages;
        _state.ImportFbxRequested += PickFbx;
        _state.ExportFbxRequested += ExportFbx;
        _state.DocumentChanged += new CatalogueReader(_state).Follow;
        _state.DocumentChanged += new AnimationListReader(_state).Follow;
        _state.Animations.ClipRequested += _animations.Play;
        _state.Animations.OpenFileRequested += PickAnimations;
        ExchangeAnimations();
        if (startupMode is { } mode) _state.Viewport.Mode = mode;
        if (startupFile is not null) _opener.Start(startupFile);
        _window.IsVisible = true;
    }

    private void ExchangeAnimations()
    {
        _mods = new ModFolder(_state);
        _exchange = new BackgroundJob(_state);
        AnimationImporting importing = new(_state, _exchange, _animations, _mods);
        _state.Animations.Exchange.ExportRequested += new AnimationExporting(_state, _exchange).Export;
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

    private static string[] Pictures(string? folder)
    {
        DialogResult result = Dialog.FileOpenMultiple("png,jpg,jpeg,tga,bmp", folder);
        return result.IsOk ? [.. result.Paths] : [];
    }

    // The plan for a picture: how the game would store a texture of this name, from its size and pixels.
    private TexturePlan PlanFor(TextureGame game, string name, LoadedPicture picture) =>
        TextureRules.Plan(game, name, picture.Width, picture.Height, PictureTraitsReader.Measure(picture.Rgba, picture.Width, picture.Height), _state.TextureQualitySteps);

    // Asks for pictures and adds them all to the file as one edit, so a single undo takes them all back.
    private void AddTextures()
    {
        if (_state.Document is not { Editor: not null } document) return;
        if (_state.Game is not { } game)
        {
            _state.Message = "The game of this file is not known; pick one under General > File > Game Profile.";
            return;
        }

        string[] paths = Pictures(Path.GetDirectoryName(document.Path));
        if (paths.Length == 0) return;
        List<ModelEdit> edits = [];
        HashSet<string> taken = [.. document.Textures.Select(t => t.Name)];
        try
        {
            foreach (string path in paths)
            {
                LoadedPicture picture = TextureBaker.Read(path);
                string stem = Path.GetFileNameWithoutExtension(path), name = stem;
                for (int n = 2; !taken.Add(name); n++) name = $"{stem}_{n}";
                edits.Add(new AddTexture(name, picture.Width, picture.Height, picture.Rgba, PlanFor(game, name, picture)));
            }

            _state.Edit(edits.Count == 1 ? edits[0] : new Batch($"Add {edits.Count} Textures", edits));
            if (_state.Message is null) _state.Message = $"Added {edits.Count} texture{(edits.Count == 1 ? "" : "s")} as {GameProfiles.Name(game)} would store them. Plug them into materials on the Materials tab.";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            _state.Message = e.Message;
        }
    }

    // Asks for the game's own texture files and adds their textures as one edit. A BNTX is copied as it is; a TXTG is decoded and encoded again as the rules say. A name the file already has is skipped.
    // These are not written out again on save unless their format is changed: they came from the game's files, which are left as they are.
    private void AddGameTextures()
    {
        if (_state.Document is not { Editor: not null } document) return;
        DialogResult result = Dialog.FileOpenMultiple("bntx,txtg,zs", Path.GetDirectoryName(document.Path));
        if (!result.IsOk) return;
        List<ModelEdit> edits = [];
        HashSet<string> taken = [.. document.Textures.Where(t => !t.Shared).Select(t => t.Name)];
        int skipped = 0;
        try
        {
            foreach (string path in result.Paths)
            {
                (List<(string Name, byte[] Bntx)> bntx, List<(string Name, LoadedPicture Picture)> pictures) = TextureBaker.ReadGameFile(path, _state.Settings.RomfsPaths);
                foreach ((string name, byte[] bytes) in bntx)
                    if (taken.Add(name)) edits.Add(new AddGameTexture(name, bytes)); else skipped++;
                foreach ((string name, LoadedPicture picture) in pictures)
                {
                    if (_state.Game is not { } game) throw new InvalidOperationException("The game of this file is not known; pick one under General > File > Game Profile.");
                    if (taken.Add(name)) edits.Add(new AddTexture(name, picture.Width, picture.Height, picture.Rgba, PlanFor(game, name, picture), WriteGameFile: false)); else skipped++;
                }
            }

            if (edits.Count == 0)
            {
                _state.Message = skipped > 0 ? "Every texture in those files is already in this file." : "Those files hold no textures.";
                return;
            }

            _state.Edit(edits.Count == 1 ? edits[0] : new Batch($"Add {edits.Count} Textures", edits));
            if (_state.Message is null) _state.Message = $"Added {edits.Count} texture{(edits.Count == 1 ? "" : "s")} from the game's files" + (skipped == 0 ? "." : $"; skipped {skipped} already in the file.");
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            _state.Message = e.Message;
        }
    }

    // Asks for an FBX file and hands its bytes to the import window, which reads them with the options the user sets.
    private void PickFbx()
    {
        if (_state.Document is not { Editor: not null } document) return;
        DialogResult result = Dialog.FileOpen("fbx", Path.GetDirectoryName(document.Path));
        if (!result.IsOk) return;
        try { _state.FbxToImport = new FbxSource(result.Path, File.ReadAllBytes(result.Path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _state.Message = e.Message; }
    }

    // The first model of the open file as an FBX, with the pictures of its materials' colour textures next to it when asked.
    private void ExportFbx(bool skeleton, bool textures)
    {
        if (_state.Document is not { Editor: { } editor } document || document.Models.Count == 0) return;
        DialogResult result = Dialog.FileSave("fbx", Path.GetDirectoryName(document.Path));
        if (!result.IsOk) return;
        string path = Path.ChangeExtension(result.Path, ".fbx"), folder = Path.GetFileNameWithoutExtension(path) + "_textures";
        try
        {
            string? pictures = null;
            if (textures)
            {
                HashSet<string> wanted = [.. document.Models[0].Materials.Select(AlbedoPicker.Pick).OfType<string>()];
                List<string> skipped = [];
                if (wanted.Count > 0 && TextureImages.Write(editor.Write(), wanted, ImageFileKind.Png, Path.Combine(Path.GetDirectoryName(path)!, folder), skipped).Count > 0) pictures = folder;
            }

            File.WriteAllBytes(path, FbxExporter.Write(document, 0, new FbxExportOptions(skeleton, pictures)));
            _state.Message = $"Wrote {Path.GetFileName(path)}" + (pictures is null ? "." : $" and its textures in {pictures}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            _state.Message = e.Message;
        }
    }

    // The file's own textures as image files in a folder: the selected one or all of them, as it is now (edits included, saved or not).
    private void ExportImages(bool all, ImageFileKind kind)
    {
        if (_state.Document is not { Editor: { } editor } document) return;
        HashSet<string>? names = all ? null : _state.SelectedTexture >= 0 && _state.SelectedTexture < document.Textures.Count ? [document.Textures[_state.SelectedTexture].Name] : null;
        if (!all && names is null) return;
        DialogResult folder = Dialog.FolderPicker(Path.GetDirectoryName(document.Path));
        if (!folder.IsOk) return;
        try
        {
            List<string> skipped = [];
            List<string> written = TextureImages.Write(editor.Write(), names, kind, folder.Path, skipped);
            _state.Message = $"Wrote {written.Count} image file{(written.Count == 1 ? "" : "s")} to {folder.Path}." + (skipped.Count == 0 ? "" : $" Skipped {skipped.Count}: {skipped[0]}");
        }
        catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            _state.Message = e.Message;
        }
    }

    // Writes the open file back to where it came from, or to a path the user picks. A file of a game dump is read-only: it is saved into a mod folder the user picks, in the same place relative to it.
    private void SaveAs()
    {
        if (_state.Document is not { Editor: not null } document) return;
        if (GameFolders.IsVanilla(document.Path)) { SaveToMod(document); return; }
        string name = Path.GetFileName(document.Path), suffix = name.Contains('.') ? name[name.IndexOf('.')..] : "";
        DialogResult result = Dialog.FileSave(suffix.TrimStart('.'), Path.GetDirectoryName(document.Path));
        if (!result.IsOk) return;
        string path = result.Path;
        if (Path.GetExtension(path).Length == 0) path += suffix;
        Save(path);
    }

    // The model goes to <mod folder>/<its path in the romfs> and the textures added to it to the mod folder's TexToGo or Tex, so the folder can be dropped over the game's romfs as it is.
    private void SaveToMod(ModelDocument document)
    {
        string romfs = GameFolders.Find(document.Path)!;
        if (_mods.Pick(romfs) is not { } folder)
        {
            _state.Saved(false);
            return;
        }

        Save(Path.Combine(folder, Path.GetRelativePath(romfs, document.Path)), folder);
    }

    private void Save(string? target, string? modRoot = null)
    {
        if (_state.Document is not { Editor: not null } document) return;
        if (target is null && GameFolders.IsVanilla(document.Path)) { SaveToMod(document); return; }
        string path = target ?? document.Path;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            ModelSaver.Save(document, path, [.. _state.Settings.RomfsPaths, .. (GameFolders.Find(document.Path) is { } own ? new[] { own } : [])]);
            (int files, string? folder) = WriteGameTextures(path, document, modRoot);
            if (target is not null) _state.SetPath(path);
            _state.Saved(true);
            _state.Message = $"Saved {Path.GetFileName(path)}" + (files == 0 ? "." : $" and {files} texture file{(files == 1 ? "" : "s")} in {folder}.");
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            _state.Saved(false);
            _state.Message = e.Message;
        }
    }

    // The textures added to this file, and those whose format was changed, are also written as the game's own texture files, which is where Tears of the Kingdom (TexToGo, .txtg) and Ocarina of Time (Tex, .bntx.zs) look for textures by name: in the
    // romfs the model is saved into, or next to the model when it is saved somewhere else. Breath of the Wild keeps its textures in the model's own files, so it has nothing more to write.
    private (int Written, string? Folder) WriteGameTextures(string modelPath, ModelDocument document, string? modRoot)
    {
        if (_state.Game is not { } game || game == TextureGame.Botw) return (0, null);
        TextureInfo[] pending = [.. document.Textures.Where(t => t.Source is { WriteGameFile: true })];
        if (pending.Length == 0) return (0, null);
        string folder = modRoot is null ? Path.GetDirectoryName(Path.GetFullPath(modelPath))! : Path.Combine(modRoot, game == TextureGame.Totk ? "TexToGo" : "Tex");
        if (GameFolders.IsVanilla(Path.Combine(folder, "x"))) throw new InvalidOperationException("Textures are never written inside a game dump.");
        Directory.CreateDirectory(folder);
        string? romfs = GameFolders.DictionariesFor(game, document.Path, _state.Settings.RomfsPaths);
        using ZsDicSharp.ZsDic? dictionaries = game == TextureGame.Oot && romfs is not null ? ZsDicSharp.ZsDic.FromRomfs(romfs) : null;
        foreach (TextureInfo texture in pending)
        {
            TextureSource source = texture.Source!;
            byte[] bytes = TextureExport.Make(game, texture.Name, source.Plan, source.Rgba, source.Width, source.Height);
            string file = Path.Combine(folder, TextureExport.FileName(game, texture.Name));
            if (dictionaries is not null)
            {
                file += ".zs";
                bytes = dictionaries.Compress(bytes, file);
            }

            File.WriteAllBytes(file, bytes);
        }

        return (pending.Length, folder);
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
        CursorMode wanted = _state.CameraDragging ? CursorMode.Disabled : CursorMode.Normal;
        if (cursor.CursorMode != wanted) cursor.CursorMode = wanted;
    }

    private void Render(double delta)
    {
        _opener.Advance();
        _animations.Advance();
        _exchange.Advance();
        // A frame held up, by a dialog for one, moves the playing clip no further than a slow frame would.
        _state.Animations.Playback.Advance(Math.Min((float)delta, 0.1f));
        _imgui.Update((float)delta);
        _state.WindowMaximized = _window.WindowState == WindowState.Maximized;
        if (_shell.Draw(ImGui.GetIO().DisplaySize)) Quit();
        HidePointerWhileDragging();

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

        _state.GuardUnsaved(Exit);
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
