
namespace BfresStudio.Fbx;

/// <summary>Reads an FBX file, binary or text, into an imported model in the game's space.</summary>
/// <remarks>
/// <para>
/// The file's own axes and units are read and converted, so a model comes out the same however it was exported: no exporter setting for axes, scale, units or node transforms has to be matched. What
/// the options add is for the files whose settings are wrong. The result's notes say what was found and what was done, in words.
/// </para>
/// <para>
/// A file that is not an FBX, or whose records do not read, throws <see cref="InvalidDataException"/> with what was wrong.
/// </para>
/// </remarks>
public static class FbxImporter
{
    public static ImportedModel Read(byte[] file, string name, ModelImportOptions? options = null)
    {
        options ??= new ModelImportOptions();
        List<string> notes = [];

        FbxNode root;
        int version = 0;
        try
        {
            root = FbxBinaryReader.IsBinary(file) ? FbxBinaryReader.Read(file, out version) : FbxAsciiReader.IsAscii(file) ? FbxAsciiReader.Read(file) : throw new InvalidDataException("That is not an FBX file.");
        }
        catch (Exception ex) when (ex is EndOfStreamException or ArgumentException or FormatException or IOException or InvalidOperationException)
        {
            throw new InvalidDataException($"The FBX file could not be read: {ex.Message}", ex);
        }

        FbxScene scene = new(root);
        FbxSpace space = new(scene.Settings, options.RotateXDegrees, options.ScaleMultiplier);
        Describe(space, version, notes);

        FbxTransforms transforms = new(scene);
        FbxSkeletonBuilder.Result skeleton = new FbxSkeletonBuilder(scene, transforms, space, options, notes).Build();
        FbxMaterialReader materials = new(scene);
        List<ImportedMesh> meshes = new FbxMeshBuilder(scene, transforms, space, options, skeleton, materials).Build();

        notes.Add($"{skeleton.Bones.Count:N0} bone(s), {meshes.Count:N0} mesh(es), {meshes.Sum(m => m.Indices.Length / 3):N0} triangles, {materials.Materials.Count:N0} material(s).");
        if (meshes.Count > 0 && meshes.All(m => m.Normals.Length == 0)) notes.Add("The file has no normals, and none were made.");
        else if (meshes.Any(m => m.Normals.Length > 0) && root.Child("Objects")?.Children.Any(n => n.Name == "Geometry" && n.Child("LayerElementNormal") is null) == true) notes.Add("Some meshes had no normals, so they were made from the triangles.");
        return new ImportedModel { Name = name, Bones = skeleton.Bones, Meshes = meshes, Materials = materials.Materials, Notes = notes };
    }

    private static void Describe(FbxSpace space, int version, List<string> notes)
    {
        if (version > 0) notes.Add($"FBX version {version / 1000}.{version % 1000 / 100}.");
        notes.Add(space.UnitsInCentimetres == 100f ? "The file is in metres." : space.UnitsInCentimetres == 1f ? "The file is in centimetres, converted to metres." : $"The file's unit is {space.UnitsInCentimetres:0.###} cm, converted to metres.");
        if (space.Mirrored) notes.Add("The file's axes make a left-handed system; the model was turned into the game's right-handed one and its triangles' winding was kept right.");
        else if (!space.IsGameSpace) notes.Add("The file's axes were turned to the game's.");
    }
}
