using System.Numerics;

namespace BfresStudio;

/// <summary>A model read from an interchange file, in the game's space and units and ready to be turned into a game's own model format.</summary>
/// <remarks>
/// <para>
/// Whatever the file's node transforms and triangle layout were, this is what is left: metres, Y up, the front the game's models face, right-handed. Positions are in the
/// model's space with the node transforms baked in, bones carry both their pose under their parent and their world pose at rest, meshes are triangles with their vertices joined, and skin
/// weights are per vertex, limited and adding up to one.
/// </para>
/// <para>
/// Notes says, in words for the user, what was found and changed on the way in: what the file held, parts left out, normals that were made up.
/// </para>
/// </remarks>
public sealed class ImportedModel
{
    public required string Name { get; init; }

    public required IReadOnlyList<ImportedBone> Bones { get; init; }

    public required IReadOnlyList<ImportedMesh> Meshes { get; init; }

    public required IReadOnlyList<ImportedMaterial> Materials { get; init; }

    public required IReadOnlyList<string> Notes { get; init; }

    // The sentence that says what a file held, which a reader puts among its notes.
    public static string Counted(int bones, IReadOnlyList<ImportedMesh> meshes, int materials) =>
        $"{Words.Count(bones, "bone")}, {Words.Count(meshes.Count, "mesh", "meshes")}, {Words.Count(meshes.Sum(m => m.Indices.Length / 3), "triangle")}, {Words.Count(materials, "material")}.";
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

    // A bone from where it and its parent stand in the model at rest. A reflection (a negative determinant) is taken as a negative scale on X, so the rotation stays a rotation.
    public static ImportedBone At(string name, int parent, Matrix4x4 world, Matrix4x4 parentWorld)
    {
        Matrix4x4 local = parent < 0 ? world : world * (Matrix4x4.Invert(parentWorld, out Matrix4x4 inverse) ? inverse : Matrix4x4.Identity);
        Vector3 x = new(local.M11, local.M12, local.M13), y = new(local.M21, local.M22, local.M23), z = new(local.M31, local.M32, local.M33);
        float sx = x.Length(), sy = y.Length(), sz = z.Length();
        if (Vector3.Dot(Vector3.Cross(x, y), z) < 0) sx = -sx;
        Vector3 nx = sx == 0 ? Vector3.UnitX : x / sx, ny = sy == 0 ? Vector3.UnitY : y / sy, nz = sz == 0 ? Vector3.UnitZ : z / sz;
        Matrix4x4 turn = new(nx.X, nx.Y, nx.Z, 0, ny.X, ny.Y, ny.Z, 0, nz.X, nz.Y, nz.Z, 0, 0, 0, 0, 1);
        return new ImportedBone
        {
            Name = name, ParentIndex = parent, Scale = new Vector3(sx, sy, sz), Rotation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(turn)),
            Position = local.Translation, BindWorld = world,
        };
    }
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

    // The colour sets, in the order the file numbers them.
    public required ColorSet[] Colors { get; init; }

    public required int Influences { get; init; }

    public required int[] BoneIndices { get; init; }

    public required float[] Weights { get; init; }

    public required int RigidBone { get; init; }

    public required uint[] Indices { get; init; }

    public int VertexCount => Positions.Length;
}

/// <summary>One set of vertex colours of an imported mesh.</summary>
/// <remarks><see cref="HasAlpha"/> is false for a set the file gives no alpha, whose values then have 1.</remarks>
public sealed record ColorSet(Vector4[] Values, bool HasAlpha)
{
    public bool White => Values.All(c => c.X >= 0.999f && c.Y >= 0.999f && c.Z >= 0.999f && c.W >= 0.999f);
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
/// The defaults suit a file made as glTF says, Y up and in metres. TurnDegrees turns the model about X, then Y, then Z, and ScaleMultiplier scales it, for a file made otherwise.
/// MaxInfluences limits the bones that pull on a vertex, and GenerateNormals makes the normals a file lacks.
/// </remarks>
public sealed record ModelImportOptions(float ScaleMultiplier = 1f, Vector3 TurnDegrees = default, int MaxInfluences = 4, bool GenerateNormals = true, bool SmoothNormals = true)
{
    // The finest turn the studio offers.
    public const float TurnStep = 45f;

    // An angle as the nearest step of a turn, over -180 and no more than 180 degrees.
    public static float Stepped(float degrees)
    {
        // The zero added keeps a negative zero, which would show as -0, out of the result.
        float turned = MathF.Round(degrees / TurnStep) * TurnStep % 360f + 0f;
        return turned > 180f ? turned - 360f : turned <= -180f ? turned + 360f : turned;
    }
}
