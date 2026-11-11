using System.Numerics;

namespace BfresStudio.Fbx;

/// <summary>Builds the skeleton of an FBX file: the nodes that are bones, in parents-first order, each with its pose under its parent and its world pose at rest.</summary>
/// <remarks>
/// <para>
/// A bone is a node the file calls a limb, and any node a skin cluster is linked to. The nodes between them that are not bones (the armature object an exporter puts above the bones) are not bones
/// of the result, but their transforms are in the bones' world matrices, so the bones stand where they did. A bone's rest pose is the link matrix of a cluster that names it, which is where the
/// skin was bound, and its own world matrix when no cluster does.
/// </para>
/// <para>
/// World matrices are taken to the game's space first and the poses under parents worked out from those, so a pose is right whatever the file's axes and units were. An end bone an exporter adds
/// to the tip of a chain (<c>Name_end</c>, with no weights and nothing under it) is left out on request.
/// </para>
/// </remarks>
internal sealed class FbxSkeletonBuilder(FbxScene scene, FbxTransforms transforms, FbxSpace space, ModelImportOptions options, List<string> notes)
{
    /// <summary>The bones and where each file node went in them.</summary>
    public sealed record Result(List<ImportedBone> Bones, Dictionary<long, int> IndexOf, Dictionary<long, long> NearestBone);

    public Result Build()
    {
        Dictionary<long, Matrix4x4> linkWorld = [];
        HashSet<long> skinned = [];
        foreach (FbxObject cluster in scene.Objects.Where(o => o.Kind == "Deformer" && o.Type == "Cluster"))
            foreach (FbxObject bone in scene.ChildrenOf(cluster.Id, "Model"))
            {
                skinned.Add(bone.Id);
                if (!linkWorld.ContainsKey(bone.Id) && cluster.Node.Child("TransformLink") is { } link && link.Doubles() is { Length: 16 } m) linkWorld[bone.Id] = ToMatrix(m);
            }

        List<FbxObject> models = [.. scene.Objects.Where(o => o.Kind == "Model" && (o.Type == "LimbNode" || skinned.Contains(o.Id)))];
        HashSet<long> ids = [.. models.Select(m => m.Id)];

        if (options.RemoveLeafBones) RemoveLeaves(models, ids, skinned);
        models = [.. models.OrderBy(Depth)];

        Dictionary<long, int> indexOf = [];
        Dictionary<long, long> nearest = [];
        List<ImportedBone> bones = [];
        List<Matrix4x4> worlds = [];
        foreach (FbxObject model in models)
        {
            FbxObject? parent = NearestBoneAbove(model, ids);
            int parentIndex = parent is not null && indexOf.TryGetValue(parent.Id, out int at) ? at : -1;
            Matrix4x4 world = space.ToGame(linkWorld.TryGetValue(model.Id, out Matrix4x4 link) ? link : transforms.World(model));
            Matrix4x4 local = parentIndex < 0 ? world : world * Invert(worlds[parentIndex]);
            Decompose(local, out Vector3 scale, out Quaternion rotation, out Vector3 position);

            indexOf[model.Id] = bones.Count;
            worlds.Add(world);
            bones.Add(new ImportedBone { Name = model.Name, ParentIndex = parentIndex, Scale = scale, Rotation = rotation, Position = position, BindWorld = world });
        }

        foreach (FbxObject model in scene.Objects.Where(o => o.Kind == "Model"))
            if (NearestBoneAbove(model, ids, includeSelf: true) is { } owner) nearest[model.Id] = owner.Id;
        return new Result(bones, indexOf, nearest);
    }

    private void RemoveLeaves(List<FbxObject> models, HashSet<long> ids, HashSet<long> skinned)
    {
        int removed = 0;
        foreach (FbxObject leaf in models.Where(m => m.Name.EndsWith("_end", StringComparison.Ordinal) && !skinned.Contains(m.Id) && !scene.Objects.Any(o => o.Kind == "Model" && scene.ParentModel(o)?.Id == m.Id)).ToArray())
        {
            models.Remove(leaf);
            ids.Remove(leaf.Id);
            removed++;
        }
        if (removed > 0) notes.Add($"Left out {removed:N0} end bone(s) the exporter added to the tips of chains.");
    }

    private FbxObject? NearestBoneAbove(FbxObject model, HashSet<long> ids, bool includeSelf = false)
    {
        for (FbxObject? at = includeSelf ? model : scene.ParentModel(model); at is not null; at = scene.ParentModel(at))
            if (ids.Contains(at.Id)) return at;
        return null;
    }

    private int Depth(FbxObject model)
    {
        int depth = 0;
        for (FbxObject? at = scene.ParentModel(model); at is not null; at = scene.ParentModel(at)) depth++;
        return depth;
    }

    public static Matrix4x4 ToMatrix(double[] m) => new(
        (float)m[0], (float)m[1], (float)m[2], (float)m[3], (float)m[4], (float)m[5], (float)m[6], (float)m[7],
        (float)m[8], (float)m[9], (float)m[10], (float)m[11], (float)m[12], (float)m[13], (float)m[14], (float)m[15]);

    private static Matrix4x4 Invert(Matrix4x4 m) => Matrix4x4.Invert(m, out Matrix4x4 inverse) ? inverse : Matrix4x4.Identity;

    // Scale, rotation and position of a matrix, with a reflection (a negative determinant) taken as a negative scale on X so the rotation stays a rotation.
    private static void Decompose(Matrix4x4 m, out Vector3 scale, out Quaternion rotation, out Vector3 position)
    {
        position = new Vector3(m.M41, m.M42, m.M43);
        Vector3 x = new(m.M11, m.M12, m.M13), y = new(m.M21, m.M22, m.M23), z = new(m.M31, m.M32, m.M33);
        float sx = x.Length(), sy = y.Length(), sz = z.Length();
        if (Vector3.Dot(Vector3.Cross(x, y), z) < 0) sx = -sx;
        scale = new Vector3(sx, sy, sz);

        Vector3 nx = sx == 0 ? Vector3.UnitX : x / sx, ny = sy == 0 ? Vector3.UnitY : y / sy, nz = sz == 0 ? Vector3.UnitZ : z / sz;
        Matrix4x4 r = new(nx.X, nx.Y, nx.Z, 0, ny.X, ny.Y, ny.Z, 0, nz.X, nz.Y, nz.Z, 0, 0, 0, 0, 1);
        rotation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(r));
    }
}
