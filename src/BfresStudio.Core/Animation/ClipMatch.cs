namespace BfresStudio;

/// <summary>Whether two clips, or two tracks of clips, hold the very same animation: the same targets driven by the same curves, key for key.</summary>
/// <remarks>The order tracks and curves come in does not matter, and nor do a material clip's pictures or the order of its texture names.</remarks>
public static class ClipMatch
{
    public static bool Same(AnimationClip a, AnimationClip b)
    {
        if (a.Name != b.Name || a.FrameCount != b.FrameCount || a.Loop != b.Loop) return false;
        return (a, b) switch
        {
            (SkeletalClip x, SkeletalClip y) => Each(x.Tracks, y.Tracks, t => t.Bone, Same),
            (MaterialClip x, MaterialClip y) => Each(x.Tracks, y.Tracks, t => t.Material, (one, two) => Same(one, x.Textures, two, y.Textures)),
            (VisibilityClip x, VisibilityClip y) => Each(x.Tracks, y.Tracks, t => t.Bone, (one, two) => Same(one.Visible, two.Visible)),
            _ => false,
        };
    }

    public static bool Same(BoneTrack a, BoneTrack b) =>
        a.Bone == b.Bone && a.Quaternion == b.Quaternion && a.Compensate == b.Compensate && a.Scale.Equals(b.Scale) && a.Rotation.Equals(b.Rotation) && a.Position.Equals(b.Position)
        && Each(a.Channels, b.Channels, c => c.Channel, (x, y) => Same(x.Curve, y.Curve))
        && (a.Turn is null ? b.Turn is null : b.Turn is not null && a.Turn.Keys.SequenceEqual(b.Turn.Keys));

    // A pattern's curve picks textures by number, so each clip's own list says what it picks.
    public static bool Same(MaterialTrack a, IReadOnlyList<string> texturesA, MaterialTrack b, IReadOnlyList<string> texturesB)
    {
        string Picked(IReadOnlyList<string> textures, float number) => (int)MathF.Round(number) is var at && (uint)at < (uint)textures.Count ? textures[at] : "";
        bool Pattern(PatternTrack x, PatternTrack y) => x.Texture.Shape == y.Texture.Shape && x.Texture.Before == y.Texture.Before && x.Texture.After == y.Texture.After
            && x.Texture.Keys.Count == y.Texture.Keys.Count
            && x.Texture.Keys.Zip(y.Texture.Keys).All(k => k.First.Frame == k.Second.Frame && Picked(texturesA, k.First.Value) == Picked(texturesB, k.Second.Value));
        return a.Material == b.Material
            && Each(a.Params, b.Params, p => p.Param, (x, y) => Each(x.Curves, y.Curves, c => c.Offset, (one, two) => one.Integer == two.Integer && Same(one.Curve, two.Curve)))
            && Each(a.Patterns, b.Patterns, p => p.Sampler, Pattern)
            && (a.Visibility is null ? b.Visibility is null : b.Visibility is not null && Same(a.Visibility, b.Visibility));
    }

    public static bool Same(Curve a, Curve b) => a.Shape == b.Shape && a.Before == b.Before && a.After == b.After && a.Keys.SequenceEqual(b.Keys);

    // Whether each thing of one list has its like, of the same key, in the other.
    private static bool Each<T, TKey>(IReadOnlyList<T> a, IReadOnlyList<T> b, Func<T, TKey> key, Func<T, T, bool> same) where TKey : notnull =>
        a.Count == b.Count && a.OrderBy(key).Zip(b.OrderBy(key)).All(p => EqualityComparer<TKey>.Default.Equals(key(p.First), key(p.Second)) && same(p.First, p.Second));
}
