using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>Makes a file's material animation of a material clip.</summary>
/// <remarks>
/// Where it takes the place of one, the materials, parameters, samplers and texture names that one had keep their order and the names or name hashes they were stored as, and its path and user data are
/// kept. A number that does not change is stored as a constant.
/// </remarks>
internal static class MaterialAnimWriter
{
    private const ushort Baked = 1, Looping = 4;

    public static MaterialAnim Write(MaterialClip clip, MaterialAnim? old, bool switch2, IReadOnlyDictionary<ulong, string>? names)
    {
        List<string> textures = [.. old?.TextureNames ?? []];
        textures.AddRange(clip.Textures.Where(t => !textures.Contains(t)).Distinct());
        List<MaterialAnimItem> items = [];
        int before = 0;
        Func<MaterialAnimItem, string> named = i => MaterialClipReader.Name(i.Name, i.NameHash, names);
        foreach (MaterialTrack track in InOrder(clip.Tracks, t => t.Material, old?.Items, named))
        {
            MaterialAnimItem item = MaterialItemWriter.Write(track, old?.Items.FirstOrDefault(i => named(i) == track.Material), Chosen(clip.Textures, textures), switch2, names, before);
            before += item.Curves.Count;
            items.Add(item);
        }

        return new MaterialAnim
        {
            Name = old?.Name ?? clip.Name, Path = old?.Path ?? "", Flags = (ushort)((old?.Flags ?? 0) & ~(Baked | Looping) | (clip.Loop ? Looping : 0)), Pad = old?.Pad ?? 0,
            FrameCount = clip.FrameCount, Items = items, TextureNames = textures,
            // Some of the games' animations state no size though they have curves, and some more than their curves need; one that replaces such a one says the same.
            BakedSize = old is { BakedSize: 0 } && old.Items.Any(i => i.Curves.Count > 0) ? 0 : Math.Max(old?.BakedSize ?? 0, (uint)items.Sum(i => i.Curves.Sum(BakedSize))),
            BindIndices = [.. Enumerable.Repeat(ushort.MaxValue, items.Count)], TextureBinds = [.. Enumerable.Repeat(-1L, textures.Count)], UserData = old?.UserData ?? new(),
        };
    }

    // What the file had, in the order it had it, and after it what is new, in the clip's order.
    internal static IEnumerable<T> InOrder<T, TOld>(IEnumerable<T> now, Func<T, string> name, IEnumerable<TOld>? old, Func<TOld, string> oldName)
    {
        List<string> order = [.. old?.Select(oldName) ?? []];
        return now.OrderBy(n => order.IndexOf(name(n)) is var at and >= 0 ? at : int.MaxValue);
    }

    // For each texture a clip picks from by number, its number in the file's list.
    private static int[] Chosen(IReadOnlyList<string> clip, List<string> file) => [.. clip.Select(t => file.IndexOf(t))];

    // The room the game sets aside to unpack a curve into a value a frame.
    private static long BakedSize(AnimCurve curve)
    {
        long frames = (long)(curve.EndFrame - curve.StartFrame);
        int width = curve.KeyType switch { AnimCurveKeyType.SByte => 1, AnimCurveKeyType.Int16 => 2, _ => 4 };
        long size = curve.CurveType switch
        {
            AnimCurveType.StepInt => (frames + 1) * width + 16,
            AnimCurveType.StepBool => (frames + 8) / 8 + 16,
            _ => 4 * frames + 32,
        };
        return (size + 7) & ~7L;
    }
}
