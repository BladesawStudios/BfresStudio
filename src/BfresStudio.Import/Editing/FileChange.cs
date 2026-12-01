namespace BfresStudio.Import;

/// <summary>An edit that has been made to the file: the document that shows it, and the steps that take the file back and forward again.</summary>
/// <remarks>The steps only touch the file, so they are run in turn: <see cref="Revert"/> after the edit or after <see cref="Reapply"/>.</remarks>
internal readonly record struct FileChange(ModelDocument After, Action Revert, Action Reapply);
