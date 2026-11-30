namespace BfresStudio;

/// <summary>A model file picked for import: where it came from, how it is read, and what an export of a document's model reads back as, to tell what of the file is new.</summary>
/// <remarks>The file is read each time the options change, and reading one that is not a model file throws <see cref="InvalidDataException"/> with what is wrong.</remarks>
public sealed record ModelSource(string Path, Func<ModelImportOptions, ImportedModel> Read, Func<ModelDocument, int, ImportedModel> Original);
