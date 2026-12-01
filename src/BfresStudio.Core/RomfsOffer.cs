namespace BfresStudio;

/// <summary>The offer to add a romfs folder that was found above an opened file to the romfs paths.</summary>
/// <remarks>A folder is offered unless it already is a romfs path or the user said no to it since the app started.</remarks>
public sealed class RomfsOffer(StudioSettings settings)
{
    private readonly HashSet<string> _declined = new(StringComparer.OrdinalIgnoreCase);

    // The folder waiting for the user's answer, or null.
    public string? Folder { get; private set; }

    public void Offer(string folder)
    {
        if (settings.HasRomfsPath(folder) || _declined.Contains(folder.TrimEnd('/', '\\'))) return;
        Folder = folder;
    }

    public void Answer(bool add)
    {
        if (Folder is not { } folder) return;
        Folder = null;
        if (add) settings.AddRomfsPath(folder);
        else _declined.Add(folder.TrimEnd('/', '\\'));
    }
}
