namespace BfresStudio.Import;

/// <summary>Opens a picked glTF file as a source the studio can read with the options of an import.</summary>
/// <remarks>A glTF file is one named <c>.glb</c> or <c>.gltf</c>. The file's bytes are read once, when it is opened.</remarks>
public static class ModelSources
{
    public static bool IsGltf(string path) => Path.GetExtension(path).ToLowerInvariant() is ".glb" or ".gltf";

    public static ModelSource Open(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        return new ModelSource(path, options => GltfModelReader.Read(bytes, path, options));
    }
}
