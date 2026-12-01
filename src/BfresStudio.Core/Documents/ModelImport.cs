using System.Numerics;

namespace BfresStudio;

/// <summary>Turns an imported model into the objects of a model: which of its meshes to take, the material each gets, and whether they are bound to the model's skeleton.</summary>
/// <remarks>
/// The file's bones are added to the model only when the whole skeleton is replaced. Otherwise skin weights are put on the model's bones of the same name (a bone the model skins to nothing of passes
/// its weight to the nearest bone above it that it does), and weight on a bone the model lacks is dropped (<see cref="UnmatchedBones"/> lists them). Without the skeleton every mesh rides one bone of
/// the model, at the pose it was exported in.
/// </remarks>
public static class ModelImport
{
    // For each mesh, the index of the model's material that has the name of the mesh's material, or failing that one that differs from it only in case or in a number Blender added to it, or else 0.
    public static int[] GuessMaterials(ModelData model, ImportedModel imported) =>
        [.. imported.Meshes.Select(mesh =>
        {
            string name = mesh.MaterialIndex >= 0 && mesh.MaterialIndex < imported.Materials.Count ? imported.Materials[mesh.MaterialIndex].Name : "";
            List<MaterialData> materials = [.. model.Materials];
            int at = materials.FindIndex(m => m.Name == name);
            if (at < 0) at = materials.FindIndex(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
            // Blender tells two uses of one material apart by ".001" and up.
            if (at < 0 && name.Length > 4 && name[^4] == '.' && name[^3..].All(char.IsAsciiDigit)) at = materials.FindIndex(m => m.Name == name[..^4]);
            return Math.Max(at, 0);
        })];

    // The names of the file's bones that pull on some vertex and that the model's skeleton does not have.
    public static IReadOnlyList<string> UnmatchedBones(ModelData model, ImportedModel imported)
    {
        HashSet<string> known = [.. model.Skeleton.Select(b => b.Name)], used = [];
        foreach (ImportedMesh mesh in imported.Meshes)
            for (int i = 0; i < mesh.BoneIndices.Length; i++)
                if (mesh.Weights[i] > 0 && mesh.BoneIndices[i] >= 0 && mesh.BoneIndices[i] < imported.Bones.Count) used.Add(imported.Bones[mesh.BoneIndices[i]].Name);
        return [.. used.Where(n => !known.Contains(n)).Order(StringComparer.Ordinal)];
    }

    // Something about a mesh the user should know before it is added, or null.
    public static string? Problem(ImportedMesh mesh, bool useSkeleton, ModelData model)
    {
        if (mesh.Indices.Length < 3) return "no triangles";
        if (mesh.Normals.Length == 0) return "no normals";
        if (mesh.Uvs.Length == 0 || mesh.Uvs[0].Length == 0) return "no texture coordinates";
        if (useSkeleton && mesh.Influences == 0 && model.Skeleton.Count > 0) return "not skinned, so it rides one bone";
        return null;
    }

    // model is the model as it stands, whose object of a mesh's name, material or failing both whose first says what vertex data the mesh is to have.
    public static AddShapes ToEdit(ModelData model, int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, bool useSkeleton, int rigidBone)
    {
        List<NewShape> shapes = [];
        for (int i = 0; i < meshes.Count; i++)
        {
            ImportedMesh mesh = imported.Meshes[meshes[i]];
            float[] positions = Flatten(mesh.Positions), normals = Flatten(mesh.Normals);
            float[] uvs = mesh.Uvs.Length > 0 && mesh.Uvs[0].Length == mesh.Positions.Length ? [.. mesh.Uvs[0].SelectMany(u => new[] { u.X, u.Y })] : [];
            NewSkin? skin = useSkeleton && mesh.Influences > 0 ? new NewSkin([.. imported.Bones.Select(b => b.Name)], mesh.Influences, mesh.BoneIndices, mesh.Weights) : null;
            string? rides = mesh.RigidBone >= 0 && mesh.RigidBone < imported.Bones.Count ? imported.Bones[mesh.RigidBone].Name : null;
            int material = materials[i];
            ShapeData? replaced = model.Shapes.FirstOrDefault(s => s.Name == mesh.Name);
            ShapeData? layout = replaced ?? model.Shapes.FirstOrDefault(s => s.MaterialIndex == material) ?? (model.Shapes.Count > 0 ? model.Shapes[0] : null);
            string[] frames = [.. (layout?.Attributes ?? []).Where(a => a is "_b0" or "_t1" or "_b1")];
            shapes.Add(new NewShape(mesh.Name, material, positions, normals, uvs, mesh.Indices, skin, rides, Channels: MeshChannels.Of(mesh, layout, replaced), Frames: frames));
        }

        return new AddShapes(modelIndex, shapes, rigidBone);
    }

    // Every object of the model is deleted, the skeleton is replaced by the file's bones and the chosen meshes are added, skinned to them. It is one edit, so one undo restores the old model. Where the
    // file's bones are the model's own, the skeleton stays and so does every object the file draws no differently.
    public static Batch ToReplaceEdit(ModelData model, int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, ImportMatch? match = null)
    {
        if (imported.Bones.Count == 0) throw new InvalidOperationException("The file has no bones to make the skeleton from.");
        if (match is { Skeleton: true }) return ToReplaceObjectsEdit(model, modelIndex, imported, meshes, materials, true, 0, match);
        List<ModelEdit> edits = [.. Enumerable.Range(0, model.Shapes.Count).Reverse().Select(i => (ModelEdit)new DeleteShape(modelIndex, i))];
        edits.Add(new ReplaceSkeleton(modelIndex, [.. imported.Bones.Select(b => new NewBone(b.Name, b.ParentIndex, b.Scale, b.Rotation, b.Position, b.BindWorld))]));
        edits.Add(Hung(ToEdit(model, modelIndex, imported, meshes, materials, true, 0), model));
        return new Batch("Replace Skeleton and Objects", edits);
    }

    // Deletes every object of the model, then adds the chosen meshes; the model's skeleton stays. It is one edit, so one undo brings the old objects back. An object that a chosen mesh draws no differently
    // is left as it is, with the material chosen for it, and so is one the file could not hold; an edit of nothing means the file is the model as it stands.
    public static Batch ToReplaceObjectsEdit(ModelData model, int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, bool useSkeleton, int rigidBone, ImportMatch? match = null)
    {
        // For each chosen mesh that stands for an object as it is, that object. Binding meshes otherwise than to the skeleton changes them all.
        Dictionary<int, int> kept = [];
        for (int i = 0; i < meshes.Count; i++)
            if (useSkeleton && match is not null && match.Kept.TryGetValue(meshes[i], out int shape)) kept[i] = shape;
        // Objects with nothing to put in a file go only where the file brings another model altogether.
        HashSet<int> stays = [.. kept.Values.Concat(match is not null && (kept.Count > 0 || match.Relit.Count > 0 || meshes.Count == 0) ? match.Unwritten : [])];
        List<ModelEdit> edits = [.. Enumerable.Range(0, model.Shapes.Count).Reverse().Where(s => !stays.Contains(s)).Select(s => (ModelEdit)new DeleteShape(modelIndex, s))];
        foreach (var (i, shape) in kept.OrderBy(p => p.Value))
            if (model.Shapes[shape].MaterialIndex != materials[i]) edits.Add(new SetShapeMaterial(modelIndex, stays.Count(s => s < shape), materials[i]));
        int[] made = [.. Enumerable.Range(0, meshes.Count).Where(i => !kept.ContainsKey(i))];
        if (made.Length > 0) edits.Add(Hung(ToEdit(model, modelIndex, imported, [.. made.Select(i => meshes[i])], [.. made.Select(i => materials[i])], useSkeleton, rigidBone), model));
        return new Batch("Replace Objects", edits);
    }

    // A mesh that takes the place of an object of its name hangs from that object's bone, which is what shows and hides it, and keeps to as many bones a vertex as the object had, since its material's
    // shaders are made for that number.
    private static AddShapes Hung(AddShapes edit, ModelData model) => edit with { Shapes = [.. edit.Shapes.Select(made => Hung(made, model))] };

    private static NewShape Hung(NewShape made, ModelData model)
    {
        if (model.Shapes.FirstOrDefault(s => s.Name == made.Name) is not { } was || (uint)was.Bone >= (uint)model.Skeleton.Count) return made;
        string bone = model.Skeleton[was.Bone].Name;
        int had = Math.Min(was.SkinCount, 4);
        if (made.Skin is { } skin) return made with { Skin = Widened(skin, had), RigidBoneName = made.RigidBoneName ?? bone };
        if (made.RigidBoneName is not { } rides || had < 1) return made;
        int count = made.Positions.Length / 3;
        return made with { Skin = Widened(new NewSkin([rides], 1, new int[count], [.. Enumerable.Repeat(1f, count)]), had), RigidBoneName = bone };
    }

    // The same skin with room for the number of bones a vertex, those added giving no weight.
    private static NewSkin Widened(NewSkin skin, int width)
    {
        if (skin.Influences >= width) return skin;
        int count = skin.Bones.Length / skin.Influences;
        int[] bones = new int[count * width];
        float[] weights = new float[count * width];
        for (int v = 0; v < count; v++)
        {
            Array.Copy(skin.Bones, v * skin.Influences, bones, v * width, skin.Influences);
            Array.Copy(skin.Weights, v * skin.Influences, weights, v * width, skin.Influences);
        }

        return new NewSkin(skin.BoneNames, width, bones, weights);
    }

    // One model of the document as it would be after the import, alone: with the chosen meshes added (or, when replacing, only the chosen meshes), each with the material it was given.
    public static ModelDocument Preview(ModelDocument document, int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, bool replace, bool withImages, bool removeObjects = false)
    {
        ModelData model = document.Models[modelIndex];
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
            ? [.. imported.Bones.Select(b => new BoneData(b.Name, b.ParentIndex, b.Position, BoneRotation.Of(b.Rotation), b.Scale, b.BindWorld.Translation))]
            : model.Skeleton;
        ModelData after = model with { Shapes = shapes, Bones = bones };
        return document with { Models = [after], Images = withImages ? document.Images : null, Editor = null };
    }

    // The corners of the box that holds a document's models, or null when they have no triangles.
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
