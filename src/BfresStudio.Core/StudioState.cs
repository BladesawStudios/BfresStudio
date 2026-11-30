namespace BfresStudio;

/// <summary>Everything the panels show and edit: the viewport camera, what the viewport draws, the opened file and what is selected in it.</summary>
/// <remarks>
/// Panels hold no state of their own beyond what is on screen. The state is created once by the app and passed to every panel. <see cref="Open"/> replaces the document and resets the
/// selection; <see cref="DocumentChanged"/> tells the app to upload the new geometry and frame it. While <see cref="Opening"/> names a file that is being read, edits, undo and redo are refused.
/// </remarks>
public sealed class StudioState
{
    public OrbitCamera Camera { get; } = new();

    public ViewportSettings Viewport { get; } = new();

    public StudioSettings Settings { get; } = new();

    public ShadedSettings ShadedLook { get; } = new();

    public AnimationState Animations { get; } = new();

    public ModelDocument? Document { get; private set; }

    // The name of the file being read, or null. The one on screen stays up until it arrives, and takes no edits because they would go with it.
    public string? Opening { get; set; }

    /// <summary>The bridge that draws the Shaded mode, or null when the app has none.</summary>
    public IShadedProvider? Shaded { get; set; }

    /// <summary>The shape the details show: the one picked, or the first of those a material selected.</summary>
    public ShapeSelection? Selected { get; private set; }

    /// <summary>Every selected shape; picking a material selects all the shapes that use it.</summary>
    public IReadOnlySet<ShapeSelection> SelectedShapes => _selectedShapes;

    private readonly HashSet<ShapeSelection> _selectedShapes = [];
    private HashSet<MaterialSelection> _hidden = [];

    /// <summary>The materials whose visible bit is clear in the file, which are not drawn.</summary>
    public IReadOnlySet<MaterialSelection> HiddenMaterials => _hidden;

    private readonly HashSet<ShapeSelection> _viewHiddenShapes = [];
    private readonly HashSet<BoneSelection> _viewHiddenBones = [];

    /// <summary>The shapes the user hid from the view with the eyes of the outliner. Only the view: nothing is written to the file and undo does not touch it.</summary>
    public IReadOnlySet<ShapeSelection> ViewHiddenShapes => _viewHiddenShapes;

    /// <summary>The bones the user hid from the view, each with the bones below it.</summary>
    public IReadOnlySet<BoneSelection> ViewHiddenBones => _viewHiddenBones;

    /// <summary>Raised when the shapes or bones hidden from the view changed.</summary>
    public event Action? ViewVisibilityChanged;

    /// <summary>True when the shape is drawn: not hidden from the view and its material's visible bit is set.</summary>
    public bool IsShapeShown(int model, int shape) =>
        !_viewHiddenShapes.Contains(new ShapeSelection(model, shape)) && !(Document is { } d && (uint)model < (uint)d.Models.Count && (uint)shape < (uint)d.Models[model].Shapes.Count && IsHidden(model, d.Models[model].Shapes[shape].MaterialIndex));

    /// <summary>Hides or shows shapes in the view. Showing a shape whose material has its visible bit clear sets the bit again, so the shape actually appears.</summary>
    public void SetShapesHidden(IEnumerable<ShapeSelection> shapes, bool hidden)
    {
        List<ModelEdit> unhide = [];
        foreach (ShapeSelection shape in shapes)
        {
            if (hidden) _viewHiddenShapes.Add(shape);
            else
            {
                _viewHiddenShapes.Remove(shape);
                if (Document is { } d && (uint)shape.Model < (uint)d.Models.Count && (uint)shape.Shape < (uint)d.Models[shape.Model].Shapes.Count)
                {
                    int material = d.Models[shape.Model].Shapes[shape.Shape].MaterialIndex;
                    if (IsHidden(shape.Model, material) && !unhide.Any(e => e is SetMaterialVisible v && v.Model == shape.Model && v.Material == material)) unhide.Add(new SetMaterialVisible(shape.Model, material, true));
                }
            }
        }

        if (unhide.Count > 0) Edit(unhide.Count == 1 ? unhide[0] : new Batch("Show Materials", unhide));
        ViewVisibilityApplied();
    }

    /// <summary>Hides or shows bones of the view; the caller names a bone together with the bones below it when it means the branch.</summary>
    public void SetBonesHidden(IEnumerable<BoneSelection> bones, bool hidden)
    {
        foreach (BoneSelection bone in bones)
            if (hidden) _viewHiddenBones.Add(bone); else _viewHiddenBones.Remove(bone);
        ViewVisibilityApplied();
    }

    private void ViewVisibilityApplied()
    {
        RefreshHidden();
        ViewVisibilityChanged?.Invoke();
    }

    public bool IsHidden(int model, int material) => _hidden.Contains(new MaterialSelection(model, material));

    /// <summary>Shows or hides every shape that uses the material by setting its visible bit, as an edit that undoes.</summary>
    public void SetMaterialHidden(int model, int material, bool hidden) => Edit(new SetMaterialVisible(model, material, !hidden));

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
        // A material or bone that went (or came back) moves the ones after it, so a pick of either is dropped rather than left on the wrong one.
        if (!next.Models.Select(m => m.Materials.Count).SequenceEqual(previous.Models.Select(m => m.Materials.Count))) SelectedMaterial = null;
        if (!next.Models.Select(m => m.Skeleton.Count).SequenceEqual(previous.Models.Select(m => m.Skeleton.Count))) SelectedBone = null;
        // The hidden shapes and bones are named by index, so an edit that moves the indices takes them back.
        if (shapesChanged) _viewHiddenShapes.Clear();
        if (!next.Models.Select(m => m.Skeleton.Count).SequenceEqual(previous.Models.Select(m => m.Skeleton.Count))) _viewHiddenBones.Clear();
        if (shapesChanged)
        {
            Selected = null;
            _selectedShapes.Clear();
        }

        Animations.Follow(previous, next);
        Shaded?.DocumentEdited(next);
        RefreshHidden();
        Message = null;
        // A material put in another's place, or a texture stored another way, changes no count, but what is drawn with is new.
        bool replaced = !Sources(next).SequenceEqual(Sources(previous)) || !(next.Images ?? []).SequenceEqual(previous.Images ?? []);
        DocumentEdited?.Invoke(shapesChanged || replaced || next.Textures.Count != previous.Textures.Count || !next.Models.Select(m => m.Materials.Count).SequenceEqual(previous.Models.Select(m => m.Materials.Count)));
    }

    private static IEnumerable<string?> Sources(ModelDocument document) => document.Models.SelectMany(m => m.Materials).Select(m => m.Source);

    private void RefreshHidden()
    {
        _hidden = [];
        if (Document is { } document)
            for (int m = 0; m < document.Models.Count; m++)
                for (int i = 0; i < document.Models[m].Materials.Count; i++)
                    if (!document.Models[m].Materials[i].Visible) _hidden.Add(new MaterialSelection(m, i));
        // The game's renderer hides by material: one is hidden there when its bit is clear or when every shape that uses it is hidden from the view.
        List<int> shadedHidden = [.. _hidden.Where(h => h.Model == 0).Select(h => h.Material)];
        if (Document is { Models.Count: > 0 } first)
            foreach (var group in first.Shapes0().Where(s => s.Material >= 0).GroupBy(s => s.Material))
                if (!shadedHidden.Contains(group.Key) && group.All(s => _viewHiddenShapes.Contains(new ShapeSelection(0, s.Shape)))) shadedHidden.Add(group.Key);
        Shaded?.SetHiddenMaterials(shadedHidden);
    }

    /// <summary>Raised after an edit, with whether the shapes or materials changed (so the geometry has to be uploaded again).</summary>
    public event Action<bool>? DocumentEdited;

    /// <summary>Asks the app to write the open file back to where it was read from.</summary>
    public event Action? SaveRequested;

    /// <summary>Asks the app to let the user pick where to write the open file.</summary>
    public event Action? SaveAsRequested;

    public void RequestSave() => SaveRequested?.Invoke();

    public void RequestSaveAs() => SaveAsRequested?.Invoke();

    /// <summary>What a question about unsaved changes will do once answered, or null when none is being asked.</summary>
    public Action? PendingAfterUnsaved { get; private set; }

    /// <summary>Runs the action now, or, when the open file has unsaved changes, asks first and runs it on the answer that does not cancel.</summary>
    public void GuardUnsaved(Action proceed)
    {
        if (!Dirty) proceed();
        else PendingAfterUnsaved = proceed;
    }

    /// <summary>The answer to the unsaved changes question: save first, go on without saving, or cancel. Saving runs the action after the write, which the app reports through <see cref="Saved"/>. Going on without saving leaves the file marked unsaved until the action replaces it.</summary>
    public void AnswerUnsaved(UnsavedAnswer answer)
    {
        Action? proceed = PendingAfterUnsaved;
        PendingAfterUnsaved = null;
        if (proceed is null || answer == UnsavedAnswer.Cancel) return;
        if (answer == UnsavedAnswer.Discard)
        {
            proceed();
            return;
        }

        _afterSave = proceed;
        RequestSave();
    }

    private Action? _afterSave;

    /// <summary>Points the open document at the file it was just written to, so the title and later saves use it.</summary>
    public void SetPath(string path)
    {
        if (Document is { } document) Document = document with { Path = path };
    }

    /// <summary>Called by the app when the file was written (<paramref name="ok"/>) or could not be; it marks the file clean and carries on with what was waiting for the write.</summary>
    public void Saved(bool ok)
    {
        Action? next = _afterSave;
        _afterSave = null;
        if (!ok) return;
        Document?.Editor?.MarkSaved();
        next?.Invoke();
    }

    /// <summary>The selected bone; a shape and a bone are never selected at once.</summary>
    public BoneSelection? SelectedBone { get; private set; }

    public MaterialSelection? SelectedMaterial { get; set; }

    public int SelectedTexture { get; set; } = -1;

    /// <summary>What the Materials tab's preview draws the material on.</summary>
    public PreviewShape PreviewShape { get; set; } = PreviewShape.Mesh;

    public InspectorTab Tab { get; set; }

    public bool SettingsOpen { get; set; }

    public string? Message { get; set; }

    /// <summary>True while a drag is moving the camera, so the app hides the pointer and lets it travel without reaching the edge of the screen.</summary>
    public bool CameraDragging { get; set; }

    /// <summary>True when the app draws the window's title bar itself, so the top bar carries the window buttons and a drag region.</summary>
    public bool CustomTitleBar { get; set; }

    public bool WindowMaximized { get; set; }

    /// <summary>The horizontal span of the top bar, in interface pixels, where pressing and dragging moves the window; the app reads it when Windows asks what lies under the pointer.</summary>
    public (float From, float To, float Height) TitleDragRegion { get; set; }

    public event Action<WindowCommand>? WindowCommandRequested;

    public void RequestWindow(WindowCommand command) => WindowCommandRequested?.Invoke(command);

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

    /// <summary>Raised when the user asks to add textures from the game's own texture files (BNTX or TXTG) instead of from pictures.</summary>
    public event Action? AddGameTexturesRequested;

    public void RequestAddGameTextures() => AddGameTexturesRequested?.Invoke();

    /// <summary>Raised when the user asks to write the file's textures as image files into a folder: all of them or only the selected one, in the given kind.</summary>
    public event Action<bool, ImageFileKind>? ExportImagesRequested;

    /// <summary>How the Textures tab writes image files.</summary>
    public ImageFileKind ImageKind { get; set; }

    public void RequestExportImages(bool all) => ExportImagesRequested?.Invoke(all, ImageKind);

    /// <summary>A picked FBX file waiting in the import window: its name and bytes. The window reads it with the options the user sets and adds what they pick; null when no import is going on.</summary>
    public FbxSource? FbxToImport { get; set; }

    /// <summary>Raised when the user asks to import an FBX; the app asks which file and then sets <see cref="FbxToImport"/>.</summary>
    public event Action? ImportFbxRequested;

    /// <summary>True when the import window was asked to add the objects to the model; otherwise it starts out replacing the model's objects (and skeleton, when the file has one).</summary>
    public bool FbxAddMode { get; private set; }

    public void RequestImportFbx(bool add = false)
    {
        FbxAddMode = add;
        ImportFbxRequested?.Invoke();
    }

    /// <summary>Set to open the export window, where the user picks what goes into the FBX.</summary>
    public bool FbxExportOpen { get; set; }

    /// <summary>Raised when the user has chosen what to export: the skeleton and skin weights, and the textures' pictures next to the file. The app asks where to save.</summary>
    public event Action<bool, bool>? ExportFbxRequested;

    public void RequestExportFbx(bool skeleton, bool textures) => ExportFbxRequested?.Invoke(skeleton, textures);

    public event Action? BrowseRomfsRequested;

    /// <summary>Deletes the game cache: the renderer lets go of it first, and the open model is prepared again when it is next drawn.</summary>
    public void ClearGameCache()
    {
        Shaded?.ReleaseCache();
        int failed = GameCache.Clear();
        Message = failed == 0 ? "Game cache deleted." : $"Game cache deleted except {failed} file(s) still in use.";
        Shaded?.DocumentChanged(Document);
    }

    /// <summary>Asks the app to let the user pick a folder to add to <see cref="StudioSettings.RomfsPaths"/>.</summary>
    public void RequestBrowseRomfs() => BrowseRomfsRequested?.Invoke();

    /// <summary>A romfs folder found above the opened file that is not yet a romfs path, waiting for the user to say whether to add it.</summary>
    public string? RomfsOffer { get; private set; }

    private readonly HashSet<string> _declined = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Offers a folder as a romfs path unless it already is one or the user said no to it this session.</summary>
    public void OfferRomfsPath(string folder)
    {
        if (Settings.HasRomfsPath(folder) || _declined.Contains(folder.TrimEnd('/', '\\'))) return;
        RomfsOffer = folder;
    }

    public void AnswerRomfsOffer(bool add)
    {
        if (RomfsOffer is not { } folder) return;
        RomfsOffer = null;
        if (add) Settings.AddRomfsPath(folder);
        else _declined.Add(folder.TrimEnd('/', '\\'));
    }

    /// <summary>Asks the app to let the user pick a file; the app answers with <see cref="Open"/> or a <see cref="Message"/>.</summary>
    public void RequestOpen() => OpenRequested?.Invoke();

    public void Open(ModelDocument document)
    {
        Document = document;
        _viewHiddenShapes.Clear();
        _viewHiddenBones.Clear();
        Selected = null;
        _selectedShapes.Clear();
        SelectedBone = null;
        SelectedMaterial = null;
        SelectedTexture = -1;
        Message = null;
        Animations.Close();
        var (min, max) = document.Bounds;
        Camera.Frame((min + max) / 2f, MathF.Max((max - min).Length() / 2f, 0.01f));
        DocumentChanged?.Invoke();
        Shaded?.DocumentChanged(document);
        RefreshHidden();
    }

    /// <summary>Selects a shape (or nothing) and, with it, the material the shape uses.</summary>
    public void SelectShape(ShapeSelection? selection)
    {
        Selected = selection;
        _selectedShapes.Clear();
        if (selection is { } one) _selectedShapes.Add(one);
        if (selection is not null) SelectedBone = null;
        if (selection is not { } s || Document is null) return;
        ModelData model = Document.Models[s.Model];
        int material = model.Shapes[s.Shape].MaterialIndex;
        if (material >= 0 && material < model.Materials.Count) SelectedMaterial = new MaterialSelection(s.Model, material);
    }

    /// <summary>Picks a material and selects every shape of the model that uses it.</summary>
    public void SelectMaterial(MaterialSelection selection)
    {
        SelectedMaterial = selection;
        SelectedBone = null;
        _selectedShapes.Clear();
        Selected = null;
        if (Document is not { } document) return;
        ModelData model = document.Models[selection.Model];
        for (int s = 0; s < model.Shapes.Count; s++)
            if (model.Shapes[s].MaterialIndex == selection.Material)
            {
                ShapeSelection shape = new(selection.Model, s);
                _selectedShapes.Add(shape);
                Selected ??= shape;
            }
    }

    /// <summary>Selects a bone (or nothing), which deselects the shape.</summary>
    public void SelectBone(BoneSelection? selection)
    {
        SelectedBone = selection;
        if (selection is not null)
        {
            Selected = null;
            _selectedShapes.Clear();
        }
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
