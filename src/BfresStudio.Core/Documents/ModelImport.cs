using System.Numerics;

namespace BfresStudio;

/// <summary>Turns an imported model into the objects of a model: which of its meshes to take, the material each gets, and whether they are bound to the model's skeleton.</summary>
/// <remarks>
/// Bones are only added when replacing the skeleton. Otherwise weights map to same-named bones (unused file bones pass weight up), unmatched weight is dropped (<see cref="UnmatchedBones"/>), and
/// without a skeleton every mesh rides one bone.
/// </remarks>
public static class ModelImport
{
    // Matches by material name, then ignoring case and Blender's number suffix, else material 0.
    public static int[] GuessMaterials(ModelData model, ImportedModel imported) =>
        [.. imported.Meshes.Select(mesh =>
        {
            string name = mesh.MaterialIndex >= 0 && mesh.MaterialIndex < imported.Materials.Count ? imported.Materials[mesh.MaterialIndex].Name : "";
            List<MaterialData> materials = [.. model.Materials];
            int at = materials.FindIndex(m => m.Name == name);
            if (at < 0) at = materials.FindIndex(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
            // Blender numbers duplicate materials ".001" and up.
            if (at < 0 && name.Length > 4 && name[^4] == '.' && name[^3..].All(char.IsAsciiDigit)) at = materials.FindIndex(m => m.Name == name[..^4]);
            return Math.Max(at, 0);
        })];

    // Weighted bones the model's skeleton lacks.
    public static IReadOnlyList<string> UnmatchedBones(ModelData model, ImportedModel imported)
    {
        HashSet<string> known = [.. model.Skeleton.Select(b => b.Name)], used = [];
        foreach (ImportedMesh mesh in imported.Meshes)
            for (int i = 0; i < mesh.BoneIndices.Length; i++)
                if (mesh.Weights[i] > 0 && mesh.BoneIndices[i] >= 0 && mesh.BoneIndices[i] < imported.Bones.Count) used.Add(imported.Bones[mesh.BoneIndices[i]].Name);
        return [.. used.Where(n => !known.Contains(n)).Order(StringComparer.Ordinal)];
    }

    // A warning to show before the mesh is added, or null.
    public static string? Problem(ImportedMesh mesh, bool useSkeleton, ModelData model)
    {
        if (mesh.Indices.Length < 3) return "no triangles";
        if (mesh.Normals.Length == 0) return "no normals";
        if (mesh.Uvs.Length == 0 || mesh.Uvs[0].Length == 0) return "no texture coordinates";
        if (useSkeleton && mesh.Influences == 0 && model.Skeleton.Count > 0) return "not skinned, so it rides one bone";
        return null;
    }

    // Each mesh takes its vertex layout from the object with its name, else its material, else the first.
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

    // Replaces objects and skeleton in one edit. Where the bones are the model's own, the skeleton and every unchanged object stay.
    public static Batch ToReplaceEdit(ModelData model, int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, ImportMatch? match = null)
    {
        if (imported.Bones.Count == 0) throw new InvalidOperationException("The file has no bones to make the skeleton from.");
        if (match is { Skeleton: true }) return ToReplaceObjectsEdit(model, modelIndex, imported, meshes, materials, true, 0, match);
        List<ModelEdit> edits = [.. Enumerable.Range(0, model.Shapes.Count).Reverse().Select(i => (ModelEdit)new DeleteShape(modelIndex, i))];
        edits.Add(new ReplaceSkeleton(modelIndex, [.. imported.Bones.Select(b => new NewBone(b.Name, b.ParentIndex, b.Scale, b.Rotation, b.Position, b.BindWorld))]));
        edits.Add(Hung(ToEdit(model, modelIndex, imported, meshes, materials, true, 0), model));
        return new Batch("Replace Skeleton and Objects", edits);
    }

    // Replaces the objects and keeps the skeleton, in one edit; unchanged objects keep their chosen material, as do those the file couldn't hold. An empty edit means nothing differs.
    public static Batch ToReplaceObjectsEdit(ModelData model, int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, bool useSkeleton, int rigidBone, ImportMatch? match = null)
    {
        // Mesh to unchanged object. Binding other than to the skeleton changes them all.
        Dictionary<int, int> kept = [];
        for (int i = 0; i < meshes.Count; i++)
            if (useSkeleton && match is not null && match.Kept.TryGetValue(meshes[i], out int shape)) kept[i] = shape;
        // Objects a file can't hold are dropped only when the file brings a different model altogether.
        HashSet<int> stays = [.. kept.Values.Concat(match is not null && (kept.Count > 0 || match.Relit.Count > 0 || meshes.Count == 0) ? match.Unwritten : [])];
        List<ModelEdit> edits = [.. Enumerable.Range(0, model.Shapes.Count).Reverse().Where(s => !stays.Contains(s)).Select(s => (ModelEdit)new DeleteShape(modelIndex, s))];
        foreach (var (i, shape) in kept.OrderBy(p => p.Value))
            if (model.Shapes[shape].MaterialIndex != materials[i]) edits.Add(new SetShapeMaterial(modelIndex, stays.Count(s => s < shape), materials[i]));
        int[] made = [.. Enumerable.Range(0, meshes.Count).Where(i => !kept.ContainsKey(i))];
        if (made.Length > 0) edits.Add(Hung(ToEdit(model, modelIndex, imported, [.. made.Select(i => meshes[i])], [.. made.Select(i => materials[i])], useSkeleton, rigidBone), model));
        return new Batch("Replace Objects", edits);
    }

    // Takes the place of the given objects of a model: they are deleted, and the meshes come in their stead, the first under the name of the first object and so on, so each keeps that object's bone, vertex
    // layout and detail levels. Meshes past the objects join as new ones.
    public static Batch ToReplaceSelectedEdit(ModelData model, int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, bool useSkeleton, int rigidBone, IReadOnlyList<int> targets)
    {
        int[] objects = [.. targets.Distinct().Order()];
        if (objects.Length == 0 || objects.Any(t => (uint)t >= (uint)model.Shapes.Count)) throw new InvalidOperationException("Pick the objects to replace.");
        List<ModelEdit> edits = [.. objects.Reverse().Select(t => (ModelEdit)new DeleteShape(modelIndex, t))];
        if (meshes.Count > 0) edits.Add(Hung(ToEdit(model, modelIndex, Named(imported, meshes, [.. objects.Select(t => model.Shapes[t].Name)]), meshes, materials, useSkeleton, rigidBone), model));
        return new Batch(objects.Length == 1 ? "Replace Object" : "Replace Objects", edits);
    }

    // The model with the wanted meshes, in order, under the names given.
    private static ImportedModel Named(ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<string> names)
    {
        ImportedMesh[] renamed = [.. imported.Meshes];
        for (int k = 0; k < meshes.Count && k < names.Count; k++)
        {
            ImportedMesh mesh = imported.Meshes[meshes[k]];
            renamed[meshes[k]] = new ImportedMesh
            {
                Name = names[k], MaterialIndex = mesh.MaterialIndex, Positions = mesh.Positions, Normals = mesh.Normals, Uvs = mesh.Uvs, Colors = mesh.Colors, Influences = mesh.Influences, BoneIndices = mesh.BoneIndices,
                Weights = mesh.Weights, RigidBone = mesh.RigidBone, Indices = mesh.Indices,
            };
        }

        return new ImportedModel { Name = imported.Name, Bones = imported.Bones, Meshes = renamed, Materials = imported.Materials, Notes = imported.Notes };
    }

    // A mesh replacing a same-named object keeps its bone, which shows and hides it, and its bones per vertex, which the material's shaders are built for.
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

    // The added bones carry no weight.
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

    // The one model as the import would leave it.
    public static ModelDocument Preview(ModelDocument document, int modelIndex, ImportedModel imported, IReadOnlyList<int> meshes, IReadOnlyList<int> materials, bool replace, bool withImages, bool removeObjects = false, IReadOnlySet<int>? without = null)
    {
        ModelData model = document.Models[modelIndex];
        List<ShapeData> shapes = replace || removeObjects ? [] : [.. model.Shapes.Where((_, i) => without?.Contains(i) != true)];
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

    // Every triangle corner in the document.
    public static IEnumerable<Vector3> Points(ModelDocument document) => document.Models.SelectMany(m => m.Shapes)
        .SelectMany(s => s.Indices.Distinct().Select(i => new Vector3(s.Positions[i * 3], s.Positions[i * 3 + 1], s.Positions[i * 3 + 2])));

    private static float[] Flatten(Vector3[] values)
    {
        float[] flat = new float[values.Length * 3];
        for (int i = 0; i < values.Length; i++) (flat[i * 3], flat[i * 3 + 1], flat[i * 3 + 2]) = (values[i].X, values[i].Y, values[i].Z);
        return flat;
    }
}
