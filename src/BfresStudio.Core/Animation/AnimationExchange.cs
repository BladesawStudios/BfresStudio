namespace BfresStudio;

/// <summary>An animation read from a file made elsewhere, the file it is to go into unless the user picks another, and the files that already have one of its name and family.</summary>
/// <remarks>It is one row of a <see cref="PendingImport"/>.</remarks>
public sealed record ImportOffer(ImportedClip Imported, string Target, IReadOnlyList<string> HeldBy);

/// <summary>The animations of a picked file, read for one model of the open file and waiting for the user to say which to take in and where.</summary>
/// <remarks><see cref="Targets"/> are the animation files any of them can go into, and the notes are sentences about the picked file as a whole.</remarks>
public sealed record PendingImport(string Path, int Model, IReadOnlyList<ImportOffer> Offers, IReadOnlyList<string> Targets, IReadOnlyList<string> Notes);

/// <summary>A clip and the animation file it is to be written into.</summary>
/// <remarks>The file may be the open one, which takes the clip as an edit.</remarks>
public sealed record ClipPlacement(AnimationClip Clip, string Target);

/// <summary>What the user asks of animations that come in from other tools, and the window that asks it.</summary>
/// <remarks>The window raises the requests and the app answers them. Animations go out with their model, through <see cref="ModelExchange"/>. It belongs to the main thread.</remarks>
public sealed class AnimationExchange
{
    // The import waiting in its window, or null.
    public PendingImport? Pending { get; set; }

    // A file to import, or null for the app to ask which; and the model it is for, or null for the app to tell from the file.
    public event Action<string?, int?>? ImportRequested;

    // The model the clips were read for, and where each is to go.
    public event Action<int, IReadOnlyList<ClipPlacement>>? ImportAccepted;

    public void RequestImport(string? path = null, int? model = null) => ImportRequested?.Invoke(path, model);

    public void Accept(IReadOnlyList<ClipPlacement> placements)
    {
        int model = Pending?.Model ?? 0;
        Pending = null;
        ImportAccepted?.Invoke(model, placements);
    }

    // Puts the window away, for what it asks about is gone.
    public void Close() => Pending = null;
}
