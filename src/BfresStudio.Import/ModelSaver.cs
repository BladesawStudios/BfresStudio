namespace BfresStudio.Import;

/// <summary>Writes the edited file of a document to disk.</summary>
/// <remarks>The file is written as <see cref="BfresOutput"/> writes every BFRES: compressed as its path asks, never into a game dump, and keeping the first version of a file it overwrites.</remarks>
public static class ModelSaver
{
    public static void Save(ModelDocument document, string path, IEnumerable<string> romfsPaths)
    {
        if (document.Editor is not { } editor) throw new InvalidOperationException("This file cannot be written.");
        BfresOutput.Write(editor.Write, path, document, romfsPaths);
    }
}
