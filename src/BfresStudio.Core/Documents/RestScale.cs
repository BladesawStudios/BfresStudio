using System.Numerics;

namespace BfresStudio;

/// <summary>Puts a model back that a program which keeps no scale on a bone at rest has saved again.</summary>
/// <remarks>
/// Blender is such a program: it moves a skinned mesh into the pose its bones have without their scale and saves that. Where a file's bones are the model's own but for scale, which none of them has, each
/// skinned vertex is moved back by what took it there and the bones get the model's scale again, so that what was not edited is the model as it is and what was edited lands where it was shaped.
/// </remarks>
public static class RestScale
{
    // original is the model as an export of it reads back. A file that is not of this kind comes back as it is.
    public static ImportedModel Restore(ImportedModel original, ImportedModel changed)
    {
        if (!BoneMatch.Unscaled(original.Bones, changed.Bones)) return changed;
        Dictionary<string, ImportedBone> named = new(StringComparer.Ordinal);
        foreach (ImportedBone bone in original.Bones) named.TryAdd(bone.Name, bone);
        // For each of the file's bones, what takes a place bound to it in the model's pose to where the file has it.
        Matrix4x4[] taken = [.. changed.Bones.Select(b => Matrix4x4.Invert(named[b.Name].BindWorld, out Matrix4x4 back) ? back * b.BindWorld : Matrix4x4.Identity)];
        ImportedBone[] bones = [.. changed.Bones.Select(b => Restored(named[b.Name], b.ParentIndex))];
        return new ImportedModel
        {
            Name = changed.Name, Bones = bones, Meshes = [.. changed.Meshes.Select(m => Restored(m, taken))], Materials = changed.Materials,
            Notes = [.. changed.Notes, "The file's bones have lost their scale, so its skinned meshes were moved back into the model's pose."],
        };
    }

    private static ImportedBone Restored(ImportedBone was, int parent) =>
        new() { Name = was.Name, ParentIndex = parent, Scale = was.Scale, Rotation = was.Rotation, Position = was.Position, BindWorld = was.BindWorld };

    private static ImportedMesh Restored(ImportedMesh mesh, Matrix4x4[] taken)
    {
        if (mesh.Influences == 0) return mesh;
        Vector3[] positions = [.. mesh.Positions], normals = [.. mesh.Normals];
        for (int v = 0; v < positions.Length; v++)
        {
            Matrix4x4 blend = default;
            for (int k = v * mesh.Influences; k < (v + 1) * mesh.Influences; k++)
                if (mesh.Weights[k] > 0f && (uint)mesh.BoneIndices[k] < (uint)taken.Length) blend += taken[mesh.BoneIndices[k]] * mesh.Weights[k];
            blend.M44 = 1f;
            if (!Matrix4x4.Invert(blend, out Matrix4x4 back)) continue;
            positions[v] = Vector3.Transform(positions[v], back);
            if (v >= normals.Length) continue;
            Vector3 turned = Vector3.TransformNormal(normals[v], back);
            if (turned != Vector3.Zero) normals[v] = Vector3.Normalize(turned);
        }

        return new ImportedMesh
        {
            Name = mesh.Name, MaterialIndex = mesh.MaterialIndex, Positions = positions, Normals = normals, Uvs = mesh.Uvs, Colors = mesh.Colors, Influences = mesh.Influences,
            BoneIndices = mesh.BoneIndices, Weights = mesh.Weights, RigidBone = mesh.RigidBone, Indices = mesh.Indices, UvSetsInFile = mesh.UvSetsInFile,
        };
    }
}
