using System.Numerics;

namespace BfresStudio.Fbx;

/// <summary>A model read from an interchange file, in the game's space and units and ready to be turned into a game's own model format.</summary>
/// <remarks>
/// <para>
/// Whatever the file's axes, units, node transforms and polygon layout were, this is what is left: metres, Y up, the front the game's models face, right-handed. Positions are in the
/// model's space with the node transforms baked in, bones carry both their pose under their parent and their world pose at rest, meshes are triangles with their vertices joined, and skin
/// weights are per vertex, limited and adding up to one.
/// </para>
/// <para>
/// Notes says, in words for the user, what was found and changed on the way in: the units the file was in, an axis that was turned, leaf bones left out, normals that were made up.
/// </para>
/// </remarks>
public sealed class ImportedModel
{
    public required string Name { get; init; }

    public required IReadOnlyList<ImportedBone> Bones { get; init; }

    public required IReadOnlyList<ImportedMesh> Meshes { get; init; }

    public required IReadOnlyList<ImportedMaterial> Materials { get; init; }

    public required IReadOnlyList<string> Notes { get; init; }
}

/// <summary>One bone of an imported skeleton: its pose under its parent and its world pose at rest.</summary>
/// <remarks>Matrices are row-vector, as the rest of the viewer's are. Parents come before their children, and a root's ParentIndex is -1.</remarks>
public sealed class ImportedBone
{
    public required string Name { get; init; }

    public required int ParentIndex { get; init; }

    public required Vector3 Scale { get; init; }

    public required Quaternion Rotation { get; init; }

    public required Vector3 Position { get; init; }

    // Where the bone stands in the model's space at rest; a skinned vertex is moved by its inverse and then by the bone's pose.
    public required Matrix4x4 BindWorld { get; init; }
}

/// <summary>A run of triangles that share a material: joined vertices, and for each the bones that pull on it.</summary>
/// <remarks>
/// <para>
/// Normals, Uvs and Colors are empty when the file had none (Normals is made when the file lacks them and the import asked). Uvs has one array per UV set, each as long as Positions.
/// </para>
/// <para>
/// Influences is the number of bones per vertex that BoneIndices and Weights are laid out for, 0 for a mesh that is not skinned. A vertex's influences that are not used have weight 0.
/// A mesh that is not skinned but hangs from a bone has RigidBone set to it, so it can ride that bone.
/// </para>
/// </remarks>
public sealed class ImportedMesh
{
    public required string Name { get; init; }

    public required int MaterialIndex { get; init; }

    public required Vector3[] Positions { get; init; }

    public required Vector3[] Normals { get; init; }

    public required Vector2[][] Uvs { get; init; }

    public required Vector4[] Colors { get; init; }

    public required int Influences { get; init; }

    public required int[] BoneIndices { get; init; }

    public required float[] Weights { get; init; }

    public required int RigidBone { get; init; }

    public required uint[] Indices { get; init; }

    // How many sets of texture coordinates the file had, of which Uvs keeps the first two. 0 when the importer did not say.
    public int UvSetsInFile { get; init; }

    public int VertexCount => Positions.Length;
}

/// <summary>A material of an imported model: its name and the textures it names, by what each is for.</summary>
/// <remarks>Textures maps a slot (<c>DiffuseColor</c>, <c>NormalMap</c>, ...) to the file name as the model gives it; Embedded holds the bytes of a texture the file carries inside it.</remarks>
public sealed class ImportedMaterial
{
    public required string Name { get; init; }

    public required IReadOnlyDictionary<string, string> Textures { get; init; }

    public required IReadOnlyDictionary<string, byte[]> Embedded { get; init; }
}

/// <summary>How a model file is read: what to turn, scale and limit, for the files whose own settings are not enough.</summary>
/// <remarks>
/// A file's axes and units are read from it and converted without being asked, so the defaults suit any export. These are for a file whose settings are wrong or missing:
/// RotateX turns the model about X in degrees (the game's rotate-90 options), ScaleMultiplier scales it after the units are converted, and FlipV turns the texture coordinates over.
/// MaxInfluences limits the bones that pull on a vertex, RemoveLeafBones takes out the end bones an exporter adds, and GenerateNormals makes the normals a file lacks.
/// </remarks>
public sealed record ModelImportOptions(
    float ScaleMultiplier = 1f,
    float RotateXDegrees = 0f,
    bool FlipV = true,
    int MaxInfluences = 4,
    bool RemoveLeafBones = true,
    bool GenerateNormals = true,
    bool SmoothNormals = true);
