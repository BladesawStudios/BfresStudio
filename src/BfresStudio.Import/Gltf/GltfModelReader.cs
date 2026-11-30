using System.Numerics;

namespace BfresStudio.Import;

/// <summary>Reads a glTF file, as a GLB or as a text file, into an imported model in the game's space.</summary>
/// <remarks>
/// <para>
/// The model comes out as the file shows it at rest: every mesh stands where its node or its skin puts it, and the bones are where the nodes are. The bones are the joints of the file's skins, with
/// what hangs from and lies between them. glTF is Y up and in metres as the game is, so the options are only for a file made otherwise. The shape keys object <see cref="GltfExporter"/> adds for
/// animation values is not part of the model.
/// </para>
/// <para>A file that is not glTF 2.0, compresses its meshes or does not read throws <see cref="InvalidDataException"/> with what was wrong.</para>
/// </remarks>
public static class GltfModelReader
{
    public static ImportedModel Read(byte[] bytes, string path, ModelImportOptions? options = null)
    {
        options ??= new ModelImportOptions();
        try { return Model(GltfFile.Read(bytes, Path.GetDirectoryName(Path.GetFullPath(path))), Path.GetFileNameWithoutExtension(path), options); }
        catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException or OverflowException or IOException)
        {
            throw new InvalidDataException($"The glTF file could not be read: {e.Message}", e);
        }
    }

    private static ImportedModel Model(GltfFile file, string name, ModelImportOptions options)
    {
        if (file.List("extensionsRequired").Any(e => e?.GetValue<string>() is { } needed && needed.Contains("compression", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The file's meshes are compressed. Export it again without compression.");
        ImportSpace space = new(Matrix4x4.CreateRotationX(float.DegreesToRadians(options.RotateXDegrees)), options.ScaleMultiplier);
        IReadOnlyList<GltfNode> nodes = GltfScene.Hierarchy(file);
        GltfSkeleton skeleton = GltfSkeleton.Read(nodes, space);
        GltfSurfaces surfaces = new(file);
        GltfMeshReader reader = new(file, nodes, skeleton, space, options, surfaces);
        List<ImportedMesh> meshes = reader.Read();
        List<string> notes = [.. reader.Notes, ImportedModel.Counted(skeleton.Bones.Count, meshes, surfaces.Materials.Count)];
        return new ImportedModel { Name = name, Bones = skeleton.Bones, Meshes = meshes, Materials = surfaces.Materials, Notes = notes };
    }
}
