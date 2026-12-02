namespace BfresStudio;

/// <summary>Everything the panels show and edit: the viewport camera, what the viewport draws, the opened file and what is selected in it.</summary>
/// <remarks>
/// Created once and passed to every panel. <see cref="Open"/> resets the selection and <see cref="DocumentChanged"/> has the app upload geometry. Edits are refused while <see cref="Opening"/> is set.
/// See also <see cref="Selection"/>, <see cref="Visibility"/>, <see cref="Unsaved"/> and <see cref="RomfsOffer"/>.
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

    public SceneVisibility Visibility => _visibility ??= new SceneVisibility(this);

    private SceneVisibility? _visibility;

    public UnsavedQuestion Unsaved => _unsaved ??= new UnsavedQuestion(this);

    private UnsavedQuestion? _unsaved;

    public RomfsOffer RomfsOffer => _romfsOffer ??= new RomfsOffer(Settings);

    private RomfsOffer? _romfsOffer;

    public SettingDraft Draft => _draft ??= new SettingDraft(this);

    private SettingDraft? _draft;

    // The open files; the one in front is what the rest of this state is about.
    public FileTabs Tabs { get; } = new();

    public ModelDocument? Document
    {
        get => _document;
        private set
        {
            _document = value;
            if (value is not null && Tabs.Current is { } tab) tab.Document = value;
        }
    }

    private ModelDocument? _document;

    // The file being read. The one on screen stays but takes no edits, which would be lost with it.
    public string? Opening { get; set; }

    // Null when the app has none.
    public IShaderSource? Shaders { get; set; }

    // Null when the app has none.
    public IShadedProvider? Shaded { get; set; }

    public bool Dirty => Document?.Editor?.Dirty == true;

    public string? UndoLabel => Document?.Editor?.UndoLabel;

    public string? RedoLabel => Document?.Editor?.RedoLabel;

    // A damaged file gets a notice; any other failure is said in Message.
    public void Failed(Exception e)
    {
        bool damaged = e is DamagedFileException;
        Message = damaged ? null : e.Message;
        if (damaged) Notices.Show(new Notice("That file is damaged!", e.Message));
    }

    // A refused edit, such as a taken name, changes nothing and says why in Message.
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
        catch (Exception e) when (e is InvalidOperationException or InvalidDataException or IOException or UnauthorizedAccessException) { Failed(e); }
    }

    // Every step that can be undone, the latest first, and every one that can be redone, the next first.
    public IReadOnlyList<string> UndoSteps => Document?.Editor?.UndoLabels ?? [];

    public IReadOnlyList<string> RedoSteps => Document?.Editor?.RedoLabels ?? [];

    // Goes back or forward until the step is the last one made: positive undoes that many, negative redoes.
    public void Jump(int steps)
    {
        for (; steps > 0 && UndoLabel is not null; steps--) Undo();
        for (; steps < 0 && RedoLabel is not null; steps++) Redo();
    }

    public void Undo()
    {
        if (Opening is null && Document is { Editor: { UndoLabel: not null } editor } document) Replace(editor.Undo(), document);
    }

    public void Redo()
    {
        if (Opening is null && Document is { Editor: { RedoLabel: not null } editor } document) Replace(editor.Redo(), document);
    }

    // Re-uploads changed geometry, drops stale selections and re-reads hidden materials.
    private void Replace(ModelDocument next, ModelDocument previous)
    {
        Document = next;
        // The card holds each vertex's bones by their place among every model's.
        bool shapesChanged = !next.Models.Select(m => (m.Shapes.Count, m.Skeleton.Count)).SequenceEqual(previous.Models.Select(m => (m.Shapes.Count, m.Skeleton.Count)));
        Selection.Follow(previous, next);
        Visibility.Follow(previous, next);

        Animations.Follow(previous, next);
        Shaded?.DocumentEdited(next);
        Visibility.Refresh();
        Message = null;
        // Some replacements change no counts but still change what is drawn.
        bool replaced = !Sources(next).SequenceEqual(Sources(previous)) || !(next.Images ?? []).SequenceEqual(previous.Images ?? []);
        DocumentEdited?.Invoke(shapesChanged || replaced || next.Textures.Count != previous.Textures.Count || !next.Models.Select(m => m.Materials.Count).SequenceEqual(previous.Models.Select(m => m.Materials.Count)));
    }

    private static IEnumerable<string?> Sources(ModelDocument document) => document.Models.SelectMany(m => m.Materials).Select(m => m.Source);

    // The flag says geometry needs uploading again.
    public event Action<bool>? DocumentEdited;

    public event Action? SaveRequested;

    public event Action? SaveAsRequested;

    public void RequestSave() => SaveRequested?.Invoke();

    public void RequestSaveAs() => SaveAsRequested?.Invoke();

    // Later saves and the title use this path.
    public void SetPath(string path)
    {
        if (Document is { } document) Document = document with { Path = path };
    }

    public int SelectedTexture { get; set; } = -1;

    // Which layer of an array texture the Textures tab shows and replaces.
    public int SelectedLayer { get; set; }

    public PreviewShape PreviewShape { get; set; } = PreviewShape.Mesh;

    public InspectorTab Tab { get; set; }

    public bool SettingsOpen { get; set; }

    public string? Message { get; set; }

    public Notices Notices { get; } = new();

    public event Action? DocumentChanged;

    public event Action? OpenRequested;

    // Takes the path of a file to open, as from the recent files.
    public event Action<string>? OpenPathRequested;

    public void RequestOpenPath(string path) => OpenPathRequested?.Invoke(path);

    // The preference, else what the open file indicates; null when neither says.
    public TextureGame? Game => Settings.GameOverride ?? (Document is null ? null : GameProfiles.Detect(Document));

    // Null until the game's models are read.
    public MaterialCatalogue? Catalogue { get; set; }

    public ShadedGame CatalogueGame { get; set; }

    public string? CatalogueRomfs { get; set; }

    // Null when idle.
    public string? CatalogueStatus { get; set; }

    public event Action? AddTextureRequested;

    // See TextureQuality.
    public int TextureQualitySteps { get; set; }

    public void RequestAddTexture() => AddTextureRequested?.Invoke();

    // Takes the texture's name.
    public event Action<string>? ReplaceTextureRequested;

    public void RequestReplaceTexture(string name) => ReplaceTextureRequested?.Invoke(name);

    // Takes what the pictures make.
    public event Action<LayeredKind>? AddLayeredRequested;

    public void RequestAddLayered(LayeredKind kind) => AddLayeredRequested?.Invoke(kind);

    public event Action? AddGameTexturesRequested;

    public void RequestAddGameTextures() => AddGameTexturesRequested?.Invoke();

    // The flag exports only the selected one.
    public event Action<bool, ImageFileKind>? ExportImagesRequested;

    public ImageFileKind ImageKind { get; set; }

    public void RequestExportImages(bool all) => ExportImagesRequested?.Invoke(all, ImageKind);

    public ModelExchange ModelExchange { get; } = new();

    public event Action? BrowseRomfsRequested;

    // The renderer lets go of the cache first and re-prepares on the next draw.
    public void ClearGameCache()
    {
        Shaded?.ReleaseCache();
        int failed = GameCache.Clear();
        Message = failed == 0 ? "Game cache deleted." : $"Game cache deleted except {Words.Count(failed, "file")} still in use.";
        Shaded?.DocumentChanged(Document);
    }

    public void RequestBrowseRomfs() => BrowseRomfsRequested?.Invoke();

    // The app answers by opening a file or setting Message.
    public void RequestOpen() => OpenRequested?.Invoke();

    // Opens the file in a tab of its own, or brings its tab forward if it is open already.
    public void Open(ModelDocument document)
    {
        if (Tabs.Find(document.Path) is { } open)
        {
            Show(open);
            return;
        }

        Store();
        Tabs.Add(new FileTab(document));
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

    // Brings a tab forward, giving the one leaving its place in the state to come back to.
    public void Show(FileTab tab)
    {
        int index = IndexOf(tab);
        if (Opening is not null || index < 0 || index == Tabs.Active) return;
        Store();
        Tabs.Active = index;
        Recall(tab);
    }

    // Closes a tab without asking; the caller has asked. The next one comes forward, or the studio is left empty.
    public void CloseTab(FileTab tab)
    {
        if (Opening is not null || IndexOf(tab) < 0) return;
        bool front = Tabs.Current == tab;
        if (front) Store();
        Tabs.Remove(tab);
        if (!front) return;
        if (Tabs.Current is { } next) Recall(next);
        else Empty();
    }

    // Brings the tab forward and closes it once any changes in it are saved or given up.
    public void RequestCloseTab(FileTab tab)
    {
        if (Opening is not null || IndexOf(tab) < 0) return;
        Show(tab);
        Unsaved.Guard(() => CloseTab(tab));
    }

    // Puts the tab in front by its number.
    public void ShowIndex(int index)
    {
        if ((uint)index < (uint)Tabs.All.Count) Show(Tabs.All[index]);
    }

    public void ShowNext(int step)
    {
        int count = Tabs.All.Count;
        if (count > 1) ShowIndex(((Tabs.Active + step) % count + count) % count);
    }

    private int IndexOf(FileTab tab)
    {
        for (int i = 0; i < Tabs.All.Count; i++)
            if (Tabs.All[i] == tab) return i;
        return -1;
    }

    // Writes the state the tab in front keeps into the tab.
    private void Store()
    {
        if (Tabs.Current is not { } tab) return;
        tab.Selection = Selection.Remember();
        tab.Hidden = Visibility.Remember();
        tab.Camera ??= new OrbitCamera();
        tab.Camera.CopyFrom(Camera);
        (tab.SelectedTexture, tab.SelectedLayer, tab.Tab) = (SelectedTexture, SelectedLayer, Tab);
    }

    private void Recall(FileTab tab)
    {
        Document = tab.Document;
        Selection.Recall(tab.Selection);
        Visibility.Recall(tab.Hidden);
        if (tab.Camera is { } camera) Camera.CopyFrom(camera);
        (SelectedTexture, SelectedLayer, Tab) = (tab.SelectedTexture, tab.SelectedLayer, tab.Tab);
        Message = null;
        Animations.Close();
        DocumentChanged?.Invoke();
        Shaded?.DocumentChanged(tab.Document);
        Visibility.Refresh();
    }

    private void Empty()
    {
        _document = null;
        Selection.Clear();
        Visibility.ShowAll();
        SelectedTexture = -1;
        Message = null;
        Animations.Close();
        DocumentChanged?.Invoke();
        Shaded?.DocumentChanged(null);
        Visibility.Refresh();
    }

    // Selects it and opens the textures tab; false if there is no such texture.
    public bool ShowTexture(string name)
    {
        int index = Document?.Textures.ToList().FindIndex(t => t.Name == name) ?? -1;
        if (index < 0) return false;
        SelectedTexture = index;
        Tab = InspectorTab.Textures;
        return true;
    }
}
