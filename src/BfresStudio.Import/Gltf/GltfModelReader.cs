using System.Numerics;

namespace BfresStudio.Import;

/// <summary>Reads a glTF file, as a GLB or as a text file, into an imported model in the game's space.</summary>
/// <remarks>
/// <para>The model comes out as the file shows it at rest. Bones are the skins' joints plus whatever hangs between and below them. The options are only for files that aren't Y up in metres, and
/// <see cref="GltfExporter"/>'s value carrier is skipped.</para>
/// <para>Throws <see cref="InvalidDataException"/> for files that aren't glTF 2.0, are mesh compressed or don't read.</para>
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
        ImportSpace space = new(BoneRotation.Euler(options.TurnDegrees * (MathF.PI / 180f)).Matrix, options.ScaleMultiplier);
        IReadOnlyList<GltfNode> nodes = GltfScene.Hierarchy(file);
        GltfSkeleton skeleton = GltfSkeleton.Read(nodes, space);
        GltfSurfaces surfaces = new(file);
        GltfMeshReader reader = new(file, nodes, skeleton, space, options, surfaces);
        List<ImportedMesh> meshes = reader.Read();
        List<string> notes = [.. reader.Notes, ImportedModel.Counted(skeleton.Bones.Count, meshes, surfaces.Materials.Count)];
        return new ImportedModel { Name = name, Bones = skeleton.Bones, Meshes = meshes, Materials = surfaces.Materials, Notes = notes };
    }
}
