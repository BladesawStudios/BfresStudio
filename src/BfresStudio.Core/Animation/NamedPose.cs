using System.Numerics;

namespace BfresStudio;

/// <summary>One word a pose writes into a material's parameter: the material and parameter by name, the byte inside the parameter and the word's bits.</summary>
public sealed record NamedWrite(string Material, string Param, int Offset, uint Bits);

/// <summary>A texture a pose puts on one of a material's shader samplers.</summary>
public sealed record NamedSwap(string Material, string Sampler, string Texture);

/// <summary>A pose of one of a document's models told by names, as a renderer that prepared the model from its file takes it.</summary>
/// <remarks>
/// <see cref="Visibility"/> holds the materials the pose draws or leaves out other than the file does. A swap names a shader sampler: each one the material assigns the changed sampler to, or the sampler
/// itself where it assigns none.
/// </remarks>
public sealed record NamedPose(IReadOnlyDictionary<string, Matrix4x4> Bones, IReadOnlyList<NamedWrite> Values, IReadOnlyList<NamedSwap> Textures,
    IReadOnlyDictionary<string, bool> Visibility, IReadOnlySet<string> HiddenShapes)
{
    public static NamedPose Of(ModelDocument document, PosedFrame frame, int modelIndex)
    {
        ModelData? model = (uint)modelIndex < (uint)document.Models.Count ? document.Models[modelIndex] : null;
        bool Has(MaterialSelection at) => at.Model == modelIndex && model is not null && (uint)at.Material < (uint)model.Materials.Count;

        Dictionary<string, Matrix4x4> bones = new(StringComparer.Ordinal);
        if (model is not null && modelIndex < frame.Models.Count && frame.Models[modelIndex] is { } posed)
            for (int i = 0; i < Math.Min(model.Skeleton.Count, posed.Bones.Length); i++) bones.TryAdd(model.Skeleton[i].Name, posed.Bones[i]);

        List<NamedSwap> swaps = [];
        Dictionary<string, bool> visibility = new(StringComparer.Ordinal);
        foreach (var (at, material) in frame.Materials.Where(m => Has(m.Key)))
        {
            MaterialData file = model!.Materials[at.Material];
            swaps.AddRange(Swaps(file, material));
            if (file.Visible != material.Visible) visibility[file.Name] = material.Visible;
        }

        return new NamedPose(bones,
            [.. frame.Writes.Where(w => Has(w.Material)).Select(w => new NamedWrite(model!.Materials[w.Material.Material].Name, w.Param, w.Offset, w.Bits))],
            swaps, visibility,
            frame.Unseen.Where(s => s.Model == modelIndex && model is not null && (uint)s.Shape < (uint)model.Shapes.Count).Select(s => model!.Shapes[s.Shape].Name).ToHashSet(StringComparer.Ordinal));
    }

    // The pose, or no pose, over changes made to the materials; the pose's own writes come after them and so win.
    public static NamedPose? Over(NamedPose? pose, IReadOnlyList<NamedWrite> changes)
    {
        if (changes.Count == 0) return pose;
        if (pose is not null) return pose with { Values = [.. changes, .. pose.Values] };
        return new NamedPose(new Dictionary<string, Matrix4x4>(), changes, [], new Dictionary<string, bool>(), new HashSet<string>());
    }

    private static IEnumerable<NamedSwap> Swaps(MaterialData file, MaterialData posed)
    {
        foreach (MaterialTexture slot in posed.Textures.Where(slot => !file.Textures.Contains(slot)))
        {
            string[] assigned = [.. (file.SamplerAssigns ?? []).Where(a => a.Value == slot.Sampler).Select(a => a.Key)];
            foreach (string sampler in assigned.Length > 0 ? assigned : [slot.Sampler]) yield return new NamedSwap(file.Name, sampler, slot.Texture);
        }
    }
}
