namespace BfresStudio;

/// <summary>What of an imported model is the model as it already is, and so is left as it is rather than made anew.</summary>
/// <remarks>
/// Found by comparing the file with an export of the model. <see cref="Kept"/> pairs same-named meshes that draw the same, <see cref="Unwritten"/> are objects a file can't hold and
/// <see cref="Skeleton"/> says the bones match. <see cref="Relit"/> meshes differ only in normals (tools may change them) and are kept until normals are asked for.
/// </remarks>
public sealed record ImportMatch(IReadOnlyDictionary<int, int> Kept, IReadOnlySet<int> Unwritten, bool Skeleton)
{
    // Kept meshes whose normals in the file differ from the model's.
    public IReadOnlySet<int> Relit { get; init; } = new HashSet<int>();

    public static ImportMatch None { get; } = new(new Dictionary<int, int>(), new HashSet<int>(), false);

    public ImportMatch Without(IReadOnlySet<int> relit) => this with { Kept = Kept.Where(p => !Relit.Contains(p.Key) || !relit.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value) };

    // original is the model as its own export reads back.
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
