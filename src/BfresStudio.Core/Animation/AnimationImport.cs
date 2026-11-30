namespace BfresStudio;

/// <summary>One clip read from a file made elsewhere, whether it takes the place of an animation the game has, and what of the file it could not take in.</summary>
/// <remarks>
/// <see cref="Unchanged"/> says the file does with this animation just what the game's does, so <see cref="Clip"/> is the game's own and there is nothing to import. Each note is a sentence for the user.
/// </remarks>
public sealed record ImportedClip(AnimationClip Clip, bool Replaces, IReadOnlyList<string> Notes)
{
    public bool Unchanged { get; init; }
}

/// <summary>The animations of a file made elsewhere, as clips for one model.</summary>
/// <remarks>Its notes are sentences about the file as a whole.</remarks>
public sealed record AnimationImport(IReadOnlyList<ImportedClip> Clips, IReadOnlyList<string> Notes);
