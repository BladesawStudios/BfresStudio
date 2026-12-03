namespace BfresStudio;

/// <summary>Which model of the open file to write out, and what the user chose to go with it: its textures' pictures and animation clips.</summary>
/// <remarks>The model itself always goes with its skeleton.</remarks>
public sealed record ModelExportRequest(int Model, bool Textures, IReadOnlyList<ClipReference> Clips);

/// <summary>The objects of a model that an import takes the place of.</summary>
public sealed record ObjectTargets(int Model, IReadOnlyList<int> Shapes);

/// <summary>What the user asks of models that go out to other tools and come back, and the windows that ask it.</summary>
/// <remarks>The windows raise the requests and the app answers them. It belongs to the main thread.</remarks>
public sealed class ModelExchange
{
    public bool ExportOpen { get; private set; }

    public bool ExportAnimations { get; private set; }

    // The picked file waiting in the import window, or null.
    public ModelSource? Pending { get; set; }

    // Otherwise the import starts out replacing the objects.
    public bool Adding { get; private set; }

    // The model whose detail levels the user is being asked about, or null.
    public int? LevelsModel { get; private set; }

    public void AskLevels(int model) => LevelsModel = model;

    public void CloseLevels() => LevelsModel = null;

    // The objects the pending import replaces, or null when it works on the whole model.
    public ObjectTargets? Targets { get; private set; }

    public event Action<ModelExportRequest>? ExportRequested;

    // A null path asks for a file.
    public event Action<string?>? ImportRequested;

    public void OpenExport(bool animations = false) => (ExportOpen, ExportAnimations) = (true, animations);

    public void CloseExport() => (ExportOpen, ExportAnimations) = (false, false);

    public void RequestExport(ModelExportRequest request)
    {
        CloseExport();
        ExportRequested?.Invoke(request);
    }

    public void RequestImport(bool add = false, string? path = null)
    {
        (Adding, Targets) = (add, null);
        ImportRequested?.Invoke(path);
    }

    // Asks for a file whose meshes take the place of the objects.
    public void RequestReplaceObjects(ObjectTargets targets, string? path = null)
    {
        (Adding, Targets) = (false, targets);
        ImportRequested?.Invoke(path);
    }

    public void Close()
    {
        CloseExport();
        Pending = null;
        Targets = null;
    }
}
