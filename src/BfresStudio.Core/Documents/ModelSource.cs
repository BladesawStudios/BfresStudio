namespace BfresStudio;

/// <summary>A model file picked for import: where it came from and how it is read.</summary>
/// <remarks>It is read each time the options change, and reading one that is not a model file throws <see cref="InvalidDataException"/> with what is wrong.</remarks>
public sealed record ModelSource(string Path, Func<ModelImportOptions, ImportedModel> Read);
