using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>What a rename does to one animation of the file: the steps that make and take back the change, and the clip as it then reads.</summary>
/// <remarks>The steps only touch the file and are run in turn, as those of a <see cref="FileChange"/> are.</remarks>
internal sealed record AnimationStep(Action Apply, Action Revert, Func<AnimationClip> Read);

/// <summary>One name changing to another in a file's animations, either in place or, where the old name is shared, as a copy under the new one.</summary>
/// <remarks>Each method gives null for an animation with nothing to change. Lists are replaced, never changed, so that taking a step back puts the old ones in place.</remarks>
internal sealed class AnimationRename(IReadOnlyDictionary<ulong, string>? names, string old, string name, bool shared)
{
    public AnimationStep? Skeletal(SkeletalAnim anim)
    {
        BoneAnim[] found = [.. anim.BoneAnims.Where(b => Is(b.Name, old))];
        if (found.Length == 0 || anim.BoneAnims.Any(b => Is(b.Name, name))) return null;
        AnimationClip Read() => AnimationReader.Skeletal(anim, names);
        if (!shared)
        {
            string[] was = [.. found.Select(b => b.Name)];
            return new(() => { foreach (BoneAnim b in found) b.Name = name; }, () => { for (int i = 0; i < found.Length; i++) found[i].Name = was[i]; }, Read);
        }

        BoneAnim source = found[0];
        BoneAnim copy = new()
        {
            Name = name, Flags = source.Flags, BeginRotate = source.BeginRotate, BeginTranslate = source.BeginTranslate, BeginBaseTranslate = source.BeginBaseTranslate,
            BaseData = source.BaseData, Curves = source.Curves, Reserved = source.Reserved, BeginCurve = anim.BoneAnims.Sum(b => b.Curves.Count),
        };
        (List<BoneAnim> bones, ushort[] binds, uint baked) = (anim.BoneAnims, anim.BindIndices, anim.BakedSize);
        List<BoneAnim> longer = [.. bones, copy];
        ushort[] bound = Longer(binds, bones.Count);
        uint more = Baked(baked, source.Curves, 32);
        return new(() => (anim.BoneAnims, anim.BindIndices, anim.BakedSize) = (longer, bound, more), () => (anim.BoneAnims, anim.BindIndices, anim.BakedSize) = (bones, binds, baked), Read);
    }

    public AnimationStep? Material(MaterialAnim anim)
    {
        bool Holds(MaterialAnimItem item, string wanted) => MaterialClipReader.Name(item.Name, item.NameHash, names) == wanted;
        MaterialAnimItem[] found = [.. anim.Items.Where(i => Holds(i, old))];
        if (found.Length == 0 || anim.Items.Any(i => Holds(i, name))) return null;
        AnimationClip Read() => MaterialClipReader.Read(anim, names);
        if (!shared)
        {
            (string Name, ulong Hash)[] was = [.. found.Select(i => (i.Name, i.NameHash))];
            return new(() => { foreach (MaterialAnimItem i in found) (i.Name, i.NameHash) = (name, 0); }, () => { for (int i = 0; i < found.Length; i++) (found[i].Name, found[i].NameHash) = was[i]; }, Read);
        }

        // The copy's curves come after all the others.
        MaterialAnimItem source = found[0];
        MaterialAnimItem copy = MaterialItemWriter.Moved(source, anim.Items.Sum(i => i.Curves.Count) - anim.Items.TakeWhile(i => i != source).Sum(i => i.Curves.Count));
        (copy.Name, copy.NameHash) = (name, 0);
        (List<MaterialAnimItem> items, ushort[] binds, uint baked) = (anim.Items, anim.BindIndices, anim.BakedSize);
        List<MaterialAnimItem> longer = [.. items, copy];
        ushort[] bound = Longer(binds, items.Count);
        uint more = baked == 0 ? 0 : baked + (uint)source.Curves.Sum(MaterialAnimWriter.BakedSize);
        return new(() => (anim.Items, anim.BindIndices, anim.BakedSize) = (longer, bound, more), () => (anim.Items, anim.BindIndices, anim.BakedSize) = (items, binds, baked), Read);
    }

    public AnimationStep? Visibility(VisibilityAnim anim)
    {
        int at = anim.Names.FindIndex(n => Is(n, old));
        if (at < 0 || anim.Names.Any(n => Is(n, name))) return null;
        AnimationClip Read() => AnimationReader.Visibility(anim, names);
        (List<string> before, bool[] starts, List<AnimCurve> curves, ushort[] binds, uint baked) = (anim.Names, anim.BaseData, anim.Curves, anim.BindIndices, anim.BakedSize);
        if (!shared)
        {
            List<string> renamed = [.. before.Select(n => Is(n, old) ? name : n)];
            return new(() => anim.Names = renamed, () => anim.Names = before, Read);
        }

        AnimCurve[] copies = [.. curves.Where(c => c.AnimDataOffset == at).Select(c => Copy(c, (uint)before.Count))];
        List<string> longer = [.. before, name];
        bool[] started = [.. starts, at >= starts.Length || starts[at]];
        List<AnimCurve> driven = [.. curves, .. copies];
        ushort[] bound = Longer(binds, before.Count);
        uint more = Baked(baked, copies, 20);
        return new(() => (anim.Names, anim.BaseData, anim.Curves, anim.BindIndices, anim.BakedSize) = (longer, started, driven, bound, more),
            () => (anim.Names, anim.BaseData, anim.Curves, anim.BindIndices, anim.BakedSize) = (before, starts, curves, binds, baked), Read);
    }

    private bool Is(string stored, string wanted) => BfresImporter.Named(stored, names) == wanted;

    // One more unbound entry, where the animation has one for each.
    private static ushort[] Longer(ushort[] binds, int count) => binds.Length == count ? [.. binds, ushort.MaxValue] : binds;

    // The space reserved to bake the copied curves, as the writers count it; an animation that states none keeps stating none.
    private static uint Baked(uint stated, IEnumerable<AnimCurve> curves, int header) =>
        stated == 0 ? 0 : stated + (uint)curves.Sum(c => (4 * (long)(c.EndFrame - c.StartFrame) + header + 7) & ~7L);

    private static AnimCurve Copy(AnimCurve curve, uint offset) => new()
    {
        Flags = curve.Flags, AnimDataOffset = offset, StartFrame = curve.StartFrame, EndFrame = curve.EndFrame, Scale = curve.Scale, Offset = curve.Offset, Delta = curve.Delta,
        CompressedHeaderWord = curve.CompressedHeaderWord, Frames = curve.Frames, Keys = curve.Keys, IntKeys = curve.IntKeys, BoolKeys = curve.BoolKeys, CompressedKeyData = curve.CompressedKeyData,
    };
}
