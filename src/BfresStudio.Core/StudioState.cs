namespace BfresStudio;

/// <summary>Everything the panels show and edit: the viewport camera, what the viewport draws, the opened file and what is selected in it.</summary>
/// <remarks>
/// Panels hold no state of their own beyond what is on screen. The state is created once by the app and passed to every panel. <see cref="Open"/> replaces the document and resets the
/// selection; <see cref="DocumentChanged"/> tells the app to upload the new geometry and frame it.
/// </remarks>
public sealed class StudioState
{
    public OrbitCamera Camera { get; } = new();

    public ViewportSettings Viewport { get; } = new();

    public StudioSettings Settings { get; } = new();

    public ShadedSettings ShadedLook { get; } = new();

    public ModelDocument? Document { get; private set; }

    /// <summary>The bridge that draws the Shaded mode, or null when the app has none.</summary>
    public IShadedProvider? Shaded { get; set; }

    /// <summary>The shape the details show: the one picked, or the first of those a material selected.</summary>
    public ShapeSelection? Selected { get; private set; }

    /// <summary>Every selected shape; picking a material selects all the shapes that use it.</summary>
    public IReadOnlySet<ShapeSelection> SelectedShapes => _selectedShapes;

    private readonly HashSet<ShapeSelection> _selectedShapes = [];
    private readonly HashSet<MaterialSelection> _hidden = [];

    /// <summary>The materials whose shapes are not drawn.</summary>
    public IReadOnlySet<MaterialSelection> HiddenMaterials => _hidden;

    public bool IsHidden(int model, int material) => _hidden.Contains(new MaterialSelection(model, material));

    /// <summary>Shows or hides every shape that uses the material, in the viewport and in the game renderer's picture.</summary>
    public void SetMaterialHidden(int model, int material, bool hidden)
    {
        MaterialSelection key = new(model, material);
        if (!(hidden ? _hidden.Add(key) : _hidden.Remove(key))) return;
        Shaded?.SetHiddenMaterials([.. _hidden.Where(h => h.Model == 0).Select(h => h.Material)]);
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

    public event Action? BrowseRomfsRequested;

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
        Selected = null;
        _selectedShapes.Clear();
        _hidden.Clear();
        SelectedBone = null;
        SelectedMaterial = null;
        SelectedTexture = -1;
        Message = null;
        var (min, max) = document.Bounds;
        Camera.Frame((min + max) / 2f, MathF.Max((max - min).Length() / 2f, 0.01f));
        DocumentChanged?.Invoke();
        Shaded?.DocumentChanged(document);
        Shaded?.SetHiddenMaterials([]);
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
