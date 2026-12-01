namespace BfresStudio;

/// <summary>Everything the panels show and edit: the viewport camera, what the viewport draws, the opened file and what is selected in it.</summary>
/// <remarks>
/// Panels hold no state of their own beyond what is on screen. The state is created once by the app and passed to every panel. <see cref="Open"/> replaces the document and resets the
/// selection; <see cref="DocumentChanged"/> tells the app to upload the new geometry and frame it. While <see cref="Opening"/> names a file that is being read, edits, undo and redo are refused.
/// What is selected is <see cref="Selection"/>, what is not drawn <see cref="Visibility"/>, and the questions asked of the user are <see cref="Unsaved"/> and <see cref="RomfsOffer"/>.
/// </remarks>
public sealed class StudioState
{
    public OrbitCamera Camera { get; } = new();

    public ViewportSettings Viewport { get; } = new();

    public StudioSettings Settings { get; } = new();

    public ShadedSettings ShadedLook { get; } = new();

    public AnimationState Animations { get; } = new();

    public HostWindow Window { get; } = new();

    public UpdateState Updates => _updates ??= new UpdateState(Settings.Updates);

    private UpdateState? _updates;

    public SceneSelection Selection => _selection ??= new SceneSelection(this);

    private SceneSelection? _selection;

    // What of the open document is not drawn.
    public SceneVisibility Visibility => _visibility ??= new SceneVisibility(this);

    private SceneVisibility? _visibility;

    public UnsavedQuestion Unsaved => _unsaved ??= new UnsavedQuestion(this);

    private UnsavedQuestion? _unsaved;

    public RomfsOffer RomfsOffer => _romfsOffer ??= new RomfsOffer(Settings);

    private RomfsOffer? _romfsOffer;

    // The shader parameter being dragged or typed.
    public ParameterDraft Parameters => _parameters ??= new ParameterDraft(this);

    private ParameterDraft? _parameters;

    public ModelDocument? Document { get; private set; }

    // The name of the file being read, or null. The one on screen stays up until it arrives, and takes no edits because they would go with it.
    public string? Opening { get; set; }

    /// <summary>What says which shader settings a material can be given, or null when the app has none.</summary>
    public IShaderSource? Shaders { get; set; }

    /// <summary>The bridge that draws the Shaded mode, or null when the app has none.</summary>
    public IShadedProvider? Shaded { get; set; }

    /// <summary>True when the open file has changes that are not written.</summary>
    public bool Dirty => Document?.Editor?.Dirty == true;

    /// <summary>A line for the user when an edit could not be made.</summary>
    public string? UndoLabel => Document?.Editor?.UndoLabel;

    public string? RedoLabel => Document?.Editor?.RedoLabel;

    /// <summary>Makes an edit to the open file; a refused one (a taken name) leaves the file as it was and says why in <see cref="Message"/>.</summary>
    public void Edit(ModelEdit edit)
    {
        if (Opening is { } coming)
        {
            Message = $"Nothing can be edited while {coming} is opening.";
            return;
        }

        if (Document is not { Editor: { } editor } document)
        {
            Message = "This file cannot be edited.";
            return;
        }

        try { Replace(editor.Apply(document, edit), document); }
        catch (InvalidOperationException e) { Message = e.Message; }
    }

    public void Undo()
    {
        if (Opening is null && Document is { Editor: { UndoLabel: not null } editor } document) Replace(editor.Undo(), document);
    }

    public void Redo()
    {
        if (Opening is null && Document is { Editor: { RedoLabel: not null } editor } document) Replace(editor.Redo(), document);
    }

    // Swaps in the edited document: what changed in the geometry is uploaded again, a selection that named a shape that moved is dropped, and the hidden materials are read from the new document.
    private void Replace(ModelDocument next, ModelDocument previous)
    {
        Document = next;
        bool shapesChanged = !next.Models.Select(m => m.Shapes.Count).SequenceEqual(previous.Models.Select(m => m.Shapes.Count));
        Selection.Follow(previous, next);
        Visibility.Follow(previous, next);

        Animations.Follow(previous, next);
        Shaded?.DocumentEdited(next);
        Visibility.Refresh();
        Message = null;
        // A material put in another's place, or a texture stored another way, changes no count, but what is drawn with is new.
        bool replaced = !Sources(next).SequenceEqual(Sources(previous)) || !(next.Images ?? []).SequenceEqual(previous.Images ?? []);
        DocumentEdited?.Invoke(shapesChanged || replaced || next.Textures.Count != previous.Textures.Count || !next.Models.Select(m => m.Materials.Count).SequenceEqual(previous.Models.Select(m => m.Materials.Count)));
    }

    private static IEnumerable<string?> Sources(ModelDocument document) => document.Models.SelectMany(m => m.Materials).Select(m => m.Source);

    /// <summary>Raised after an edit, with whether the shapes or materials changed (so the geometry has to be uploaded again).</summary>
    public event Action<bool>? DocumentEdited;

    /// <summary>Asks the app to write the open file back to where it was read from.</summary>
    public event Action? SaveRequested;

    /// <summary>Asks the app to let the user pick where to write the open file.</summary>
    public event Action? SaveAsRequested;

    public void RequestSave() => SaveRequested?.Invoke();

    public void RequestSaveAs() => SaveAsRequested?.Invoke();

    /// <summary>Points the open document at the file it was just written to, so the title and later saves use it.</summary>
    public void SetPath(string path)
    {
        if (Document is { } document) Document = document with { Path = path };
    }

    public int SelectedTexture { get; set; } = -1;

    /// <summary>What the Materials tab's preview draws the material on.</summary>
    public PreviewShape PreviewShape { get; set; } = PreviewShape.Mesh;

    public InspectorTab Tab { get; set; }

    public bool SettingsOpen { get; set; }

    public string? Message { get; set; }

    // What the user is told in a corner of the window, without being stopped.
    public Notices Notices { get; } = new();

    public event Action? DocumentChanged;

    public event Action? OpenRequested;

    /// <summary>The game whose habits new textures and materials follow: the preference when one is set, otherwise what the open file says it is from; null when neither knows.</summary>
    public TextureGame? Game => Settings.GameOverride ?? (Document is null ? null : GameProfiles.Detect(Document));

    /// <summary>Every kind of material the game has, once its models have been read; null until then.</summary>
    public MaterialCatalogue? Catalogue { get; set; }

    /// <summary>The game the catalogue was read from, for the Add Material window to name it.</summary>
    public ShadedGame CatalogueGame { get; set; }

    /// <summary>The romfs folder the catalogue was read from, for the Add Material window to find a material's model file.</summary>
    public string? CatalogueRomfs { get; set; }

    /// <summary>What the catalogue is doing ("Reading materials: 250 of 7,896 models"), or null.</summary>
    public string? CatalogueStatus { get; set; }

    /// <summary>Raised when the user asks to add a texture from a picture file; the app asks which file and makes the edit.</summary>
    public event Action? AddTextureRequested;

    /// <summary>Steps above (or below) the game's own habits that a new texture is made at: see <see cref="TextureQuality"/>.</summary>
    public int TextureQualitySteps { get; set; }

    public void RequestAddTexture() => AddTextureRequested?.Invoke();

    /// <summary>Raised when the user asks to put a picture in a texture's place, with the texture's name; the app asks for the picture and makes the edit.</summary>
    public event Action<string>? ReplaceTextureRequested;

    public void RequestReplaceTexture(string name) => ReplaceTextureRequested?.Invoke(name);

    /// <summary>Raised when the user asks to add textures from the game's own texture files (BNTX or TXTG) instead of from pictures.</summary>
    public event Action? AddGameTexturesRequested;

    public void RequestAddGameTextures() => AddGameTexturesRequested?.Invoke();

    /// <summary>Raised when the user asks to write the file's textures as image files into a folder: all of them or only the selected one, in the given kind.</summary>
    public event Action<bool, ImageFileKind>? ExportImagesRequested;

    /// <summary>How the Textures tab writes image files.</summary>
    public ImageFileKind ImageKind { get; set; }

    public void RequestExportImages(bool all) => ExportImagesRequested?.Invoke(all, ImageKind);

    /// <summary>What is asked of models that go out to other tools and come back.</summary>
    public ModelExchange ModelExchange { get; } = new();

    public event Action? BrowseRomfsRequested;

    /// <summary>Deletes the game cache: the renderer lets go of it first, and the open model is prepared again when it is next drawn.</summary>
    public void ClearGameCache()
    {
        Shaded?.ReleaseCache();
        int failed = GameCache.Clear();
        Message = failed == 0 ? "Game cache deleted." : $"Game cache deleted except {Words.Count(failed, "file")} still in use.";
        Shaded?.DocumentChanged(Document);
    }

    /// <summary>Asks the app to let the user pick a folder to add to <see cref="StudioSettings.RomfsPaths"/>.</summary>
    public void RequestBrowseRomfs() => BrowseRomfsRequested?.Invoke();

    /// <summary>Asks the app to let the user pick a file; the app answers with <see cref="Open"/> or a <see cref="Message"/>.</summary>
    public void RequestOpen() => OpenRequested?.Invoke();

    public void Open(ModelDocument document)
    {
        Document = document;
        Visibility.ShowAll();
        Selection.Clear();
        SelectedTexture = -1;
        Message = null;
        Animations.Close();
        var (min, max) = document.Bounds;
        Camera.Frame((min + max) / 2f, MathF.Max((max - min).Length() / 2f, 0.01f));
        DocumentChanged?.Invoke();
        Shaded?.DocumentChanged(document);
        Visibility.Refresh();
    }

    /// <summary>Selects the texture with this name and shows it in the textures tab, if the file has one by that name.</summary>
    public bool ShowTexture(string name)
    {
        int index = Document?.Textures.ToList().FindIndex(t => t.Name == name) ?? -1;
        if (index < 0) return false;
        SelectedTexture = index;
        Tab = InspectorTab.Textures;
        return true;
    }
}
