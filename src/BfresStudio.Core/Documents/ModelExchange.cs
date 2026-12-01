namespace BfresStudio;

/// <summary>Which model of the open file to write out, and what the user chose to go with it: its textures' pictures and animation clips.</summary>
/// <remarks>The model itself always goes with its skeleton.</remarks>
public sealed record ModelExportRequest(int Model, bool Textures, IReadOnlyList<ClipReference> Clips);

/// <summary>What the user asks of models that go out to other tools and come back, and the windows that ask it.</summary>
/// <remarks>The windows raise the requests and the app answers them. It belongs to the main thread.</remarks>
public sealed class ModelExchange
{
    // Whether the export window is open, and whether it was asked for with the animations chosen.
    public bool ExportOpen { get; private set; }

    public bool ExportAnimations { get; private set; }

    // The picked file waiting in the import window, or null.
    public ModelSource? Pending { get; set; }

    // True when the import was asked for to add to the model's objects; otherwise it starts out replacing them.
    public bool Adding { get; private set; }

    public event Action<ModelExportRequest>? ExportRequested;

    // A file to import, or null for the app to ask which.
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
        Adding = add;
        ImportRequested?.Invoke(path);
    }

    // Puts both windows away, for what they ask about is gone.
    public void Close()
    {
        CloseExport();
        Pending = null;
    }
}
