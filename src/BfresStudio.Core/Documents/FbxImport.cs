using System.Numerics;
using BfresStudio.Fbx;

namespace BfresStudio;

/// <summary>Turns an imported FBX into the objects of a model: which of its meshes to take, the material each gets, and whether they are bound to the model's skeleton.</summary>
/// <remarks>
/// The FBX's own bones are never added to the model: skin weights are put on the model's bones of the same name (a bone the model skins to nothing of passes its weight to the nearest bone above it that it does), and weight on a bone the model
/// lacks is dropped (<see cref="UnmatchedBones"/> lists them). Without the skeleton every mesh rides one bone of the model, at the pose it was exported in.
/// </remarks>
public static class FbxImport
{
    public static ImportedModel Read(byte[] file, string name, ModelImportOptions? options = null) => FbxImporter.Read(file, name, options);

    /// <summary>For each mesh, the index of the model's material that has the mesh's material's name (ignoring case), or 0 when none does.</summary>
    public static int[] GuessMaterials(ModelData model, ImportedModel imported) =>
        [.. imported.Meshes.Select(mesh =>
        {
            string name = mesh.MaterialIndex >= 0 && mesh.MaterialIndex < imported.Materials.Count ? imported.Materials[mesh.MaterialIndex].Name : "";
            int at = model.Materials.ToList().FindIndex(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
            return Math.Max(at, 0);
        })];

    /// <summary>The names of the FBX's bones that pull on some vertex and that the model's skeleton does not have.</summary>
    public static IReadOnlyList<string> UnmatchedBones(ModelData model, ImportedModel imported)
    {
        HashSet<string> known = [.. model.Skeleton.Select(b => b.Name)], used = [];
        foreach (ImportedMesh mesh in imported.Meshes)
            for (int i = 0; i < mesh.BoneIndices.Length; i++)
                if (mesh.Weights[i] > 0 && mesh.BoneIndices[i] >= 0 && mesh.BoneIndices[i] < imported.Bones.Count) used.Add(imported.Bones[mesh.BoneIndices[i]].Name);
        return [.. used.Where(n => !known.Contains(n)).Order(StringComparer.Ordinal)];
    }

    /// <summary>Something about a mesh the user should know before it is added, or null.</summary>
    public static string? Problem(ImportedMesh mesh, bool useSkeleton, ModelData model)
    {
        if (mesh.Indices.Length < 3) return "no triangles";
        if (mesh.Normals.Length == 0) return "no normals";
        if (mesh.Uvs.Length == 0 || mesh.Uvs[0].Length == 0) return "no texture coordinates";
        if (useSkeleton && mesh.Influences == 0 && model.Skeleton.Count > 0) return "not skinned, so it rides one bone";
        return null;
    }

    public static AddShapes ToEdit(int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, bool useSkeleton, int rigidBone)
    {
        List<NewShape> shapes = [];
        for (int i = 0; i < meshes.Count; i++)
        {
            ImportedMesh mesh = imported.Meshes[meshes[i]];
            float[] positions = Flatten(mesh.Positions), normals = Flatten(mesh.Normals);
            float[] uvs = mesh.Uvs.Length > 0 && mesh.Uvs[0].Length == mesh.Positions.Length ? [.. mesh.Uvs[0].SelectMany(u => new[] { u.X, u.Y })] : [];
            NewSkin? skin = useSkeleton && mesh.Influences > 0 ? new NewSkin([.. imported.Bones.Select(b => b.Name)], mesh.Influences, mesh.BoneIndices, mesh.Weights) : null;
            string? rides = mesh.RigidBone >= 0 && mesh.RigidBone < imported.Bones.Count ? imported.Bones[mesh.RigidBone].Name : null;
            shapes.Add(new NewShape(mesh.Name, materials[i], positions, normals, uvs, mesh.Indices, skin, rides));
        }

        return new AddShapes(modelIndex, shapes, rigidBone);
    }

    /// <summary>Makes the FBX the model: every object of the model is deleted, the skeleton is replaced by the file's bones and the chosen meshes are added, skinned to them. One edit, so one undo restores the old model.</summary>
    /// <remarks>Animations and attachments that name the old bones no longer match the new ones.</remarks>
    public static ModelEdit ToReplaceEdit(ModelData model, int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials)
    {
        if (imported.Bones.Count == 0) throw new InvalidOperationException("The file has no bones to make the skeleton from.");
        List<ModelEdit> edits = [.. Enumerable.Range(0, model.Shapes.Count).Reverse().Select(i => (ModelEdit)new DeleteShape(modelIndex, i))];
        edits.Add(new ReplaceSkeleton(modelIndex, [.. imported.Bones.Select(b => new NewBone(b.Name, b.ParentIndex, b.Scale, b.Rotation, b.Position, b.BindWorld))]));
        edits.Add(ToEdit(modelIndex, imported, meshes, materials, true, 0));
        return new Batch("Replace Skeleton and Objects", edits);
    }

    /// <summary>Deletes every object of the model, then adds the chosen meshes (the model's skeleton stays). One edit, so one undo brings the old objects back.</summary>
    public static ModelEdit ToReplaceObjectsEdit(ModelData model, int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, bool useSkeleton, int rigidBone)
    {
        List<ModelEdit> edits = [.. Enumerable.Range(0, model.Shapes.Count).Reverse().Select(i => (ModelEdit)new DeleteShape(modelIndex, i))];
        edits.Add(ToEdit(modelIndex, imported, meshes, materials, useSkeleton, rigidBone));
        return new Batch("Replace Objects", edits);
    }

    /// <summary>The document as the import window's "after" picture shows it: the model with the chosen meshes added (or, when replacing, only the chosen meshes on the file's skeleton), each drawn with the material it was given and the model's own textures.</summary>
    public static ModelDocument Preview(ModelDocument document, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, bool replace, bool withImages, bool removeObjects = false)
    {
        ModelData model = document.Models[0];
        List<ShapeData> shapes = replace || removeObjects ? [] : [.. model.Shapes];
        for (int i = 0; i < meshes.Count; i++)
        {
            ImportedMesh mesh = imported.Meshes[meshes[i]];
            float[] positions = Flatten(mesh.Positions), normals = mesh.Normals.Length == mesh.Positions.Length ? Flatten(mesh.Normals) : new float[mesh.Positions.Length * 3];
            float[] uvs = mesh.Uvs.Length > 0 && mesh.Uvs[0].Length == mesh.Positions.Length ? [.. mesh.Uvs[0].SelectMany(u => new[] { u.X, u.Y })] : new float[mesh.Positions.Length * 2];
            Vector3 min = new(float.MaxValue), max = new(float.MinValue);
            foreach (Vector3 p in mesh.Positions)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }

            shapes.Add(new ShapeData(mesh.Name, materials[i], positions, normals, uvs, mesh.Indices, mesh.Positions.Length == 0 ? Vector3.Zero : min, mesh.Positions.Length == 0 ? Vector3.Zero : max));
        }

        IReadOnlyList<BoneData> bones = replace
            ? [.. imported.Bones.Select(b =>
            {
                Matrix4x4 local = Matrix4x4.CreateFromQuaternion(b.Rotation);
                Vector3 degrees = BoneMath.EulerXyz(local) * (180f / MathF.PI);
                return new BoneData(b.Name, b.ParentIndex, b.Position, degrees, b.Scale, b.BindWorld.Translation);
            })]
            : model.Skeleton;
        ModelData after = model with { Shapes = shapes, Bones = bones };
        return document with { Models = [after, .. document.Models.Skip(1)], Images = withImages ? document.Images : null, Editor = null };
    }

    /// <summary>The corners of the box that holds a document's first model, or null when it has no triangles.</summary>
    public static (Vector3 Min, Vector3 Max)? Bounds(ModelDocument document)
    {
        List<ShapeData> shapes = [.. document.Models.SelectMany(m => m.Shapes).Where(s => s.Indices.Length > 0)];
        if (shapes.Count == 0) return null;
        return (shapes.Select(s => s.Min).Aggregate(Vector3.Min), shapes.Select(s => s.Max).Aggregate(Vector3.Max));
    }

    private static float[] Flatten(Vector3[] values)
    {
        float[] flat = new float[values.Length * 3];
        for (int i = 0; i < values.Length; i++) (flat[i * 3], flat[i * 3 + 1], flat[i * 3 + 2]) = (values[i].X, values[i].Y, values[i].Z);
        return flat;
    }
}
