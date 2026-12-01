namespace BfresStudio.Import;

/// <summary>Writes the edited file of a document to disk.</summary>
/// <remarks>
/// The file is written as <see cref="BfresOutput"/> writes every BFRES: compressed as its path asks, never into a game dump, and keeping the first version of a file it overwrites. A file the game reads
/// from a pack goes into the mod's pack too, as <see cref="BotwPacks"/> does.
/// </remarks>
public static class ModelSaver
{
    public static PackedSave? Save(ModelDocument document, string path, IEnumerable<string> romfsPaths, string? modRoot = null)
    {
        if (document.Editor is not { } editor) throw new InvalidOperationException("This file cannot be written.");
        string[] folders = [.. romfsPaths];
        byte[] bytes = BfresOutput.Write(editor.Write, path, document, folders);
        return BotwPacks.Follow(document, path, bytes, modRoot, folders);
    }
}
