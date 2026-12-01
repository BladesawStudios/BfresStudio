namespace BfresStudio.Import;

/// <summary>Opens a picked glTF file as a source the studio can read with the options of an import.</summary>
/// <remarks>A glTF file is one named <c>.glb</c> or <c>.gltf</c>. The file's bytes are read once, when it is opened.</remarks>
public static class ModelSources
{
    // More than any game stores; import trims.
    private const int AllInfluences = 16;

    public static bool IsGltf(string path) => Path.GetExtension(path).ToLowerInvariant() is ".glb" or ".gltf";

    public static ModelSource Open(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        return new ModelSource(path, options => GltfModelReader.Read(bytes, path, options), Exported);
    }

    // What an export of the model reads back as.
    public static ImportedModel Exported(ModelDocument document, int model) =>
        GltfModelReader.Read(GltfExporter.Write(document, model, [], textures: false).Bytes, "model.glb", new ModelImportOptions(MaxInfluences: AllInfluences));
}
