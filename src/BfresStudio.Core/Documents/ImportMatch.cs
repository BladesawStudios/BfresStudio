namespace BfresStudio;

/// <summary>What of an imported model is the model as it already is, and so is left as it is rather than made anew.</summary>
/// <remarks>
/// It is found by comparing the picked file with what exporting the model gives. <see cref="Kept"/> pairs a mesh of the file with the model's object of the same name that it draws no differently, and
/// <see cref="Unwritten"/> are the objects that have nothing a file can hold. <see cref="Skeleton"/> says the file's bones are the model's own, in the same pose. A kept mesh listed in
/// <see cref="Relit"/> has other normals than its object, which a program saving a file again may have made so; it counts as kept until its normals are asked for.
/// </remarks>
public sealed record ImportMatch(IReadOnlyDictionary<int, int> Kept, IReadOnlySet<int> Unwritten, bool Skeleton)
{
    // The meshes among those kept whose normals the file has otherwise than the model.
    public IReadOnlySet<int> Relit { get; init; } = new HashSet<int>();

    // Nothing is the same.
    public static ImportMatch None { get; } = new(new Dictionary<int, int>(), new HashSet<int>(), false);

    // The same, with the meshes of those relit that the file's normals are wanted of no longer kept.
    public ImportMatch Without(IReadOnlySet<int> relit) => this with { Kept = Kept.Where(p => !Relit.Contains(p.Key) || !relit.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value) };

    // original is the model as an export of it reads back.
    public static ImportMatch Of(ModelData model, ImportedModel original, ImportedModel changed)
    {
        ILookup<string, ImportedMesh> before = original.Meshes.ToLookup(m => m.Name, StringComparer.Ordinal);
        Dictionary<int, int> kept = [];
        HashSet<int> unwritten = [], relit = [], taken = [];
        for (int s = 0; s < model.Shapes.Count; s++)
            if (!before.Contains(model.Shapes[s].Name)) unwritten.Add(s);
        for (int i = 0; i < changed.Meshes.Count; i++)
        {
            ImportedMesh now = changed.Meshes[i];
            for (int s = 0; s < model.Shapes.Count; s++)
            {
                if (model.Shapes[s].Name != now.Name || taken.Contains(s) || before[now.Name].FirstOrDefault() is not { } was) continue;
                MeshLikeness likeness = MeshMatch.Compare(original, was, changed, now);
                if (likeness == MeshLikeness.Different) continue;
                if (likeness == MeshLikeness.Relit) relit.Add(i);
                kept[i] = s;
                taken.Add(s);
                break;
            }
        }

        return new ImportMatch(kept, unwritten, BoneMatch.Same(original.Bones, changed.Bones)) { Relit = relit };
    }
}
