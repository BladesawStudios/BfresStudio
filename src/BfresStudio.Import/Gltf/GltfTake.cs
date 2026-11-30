namespace BfresStudio.Import;

/// <summary>One animation of a glTF file as the studio's clips make it: its name, how long it runs and the clips that play in it, at most one of each family.</summary>
/// <remarks>
/// A game often keeps a skeleton's animation and its materials' under one name, and where they run equally long they share one animation of the file. Where they cannot, the later one's name says its
/// family in brackets, which <see cref="ClipName"/> takes off again.
/// </remarks>
internal sealed record GltfTake(string Name, int FrameCount, List<AnimationClip> Clips)
{
    private static readonly (ClipKind Family, string Mark)[] Marks = [(ClipKind.Skeletal, " [skeletal]"), (ClipKind.Material, " [material]"), (ClipKind.BoneVisibility, " [visibility]")];

    public static List<GltfTake> Of(IEnumerable<AnimationClip> clips)
    {
        List<GltfTake> takes = [];
        foreach (AnimationClip clip in clips)
        {
            ClipKind family = clip.Kind.Family();
            GltfTake? shared = takes.FirstOrDefault(t => t.Name == clip.Name && t.FrameCount == clip.FrameCount && t.Clips.All(c => c.Kind.Family() != family));
            if (shared is not null)
            {
                shared.Clips.Add(clip);
                continue;
            }

            string name = takes.Any(t => t.Name == clip.Name) ? clip.Name + Marks.First(m => m.Family == family).Mark : clip.Name;
            string unique = name;
            for (int n = 2; takes.Any(t => t.Name == unique); n++) unique = $"{name} ({n})";
            takes.Add(new GltfTake(unique, clip.FrameCount, [clip]));
        }

        return takes;
    }

    // The name a clip has in the game, from the name of the animation it came in.
    public static string ClipName(string animation)
    {
        foreach ((_, string mark) in Marks)
            if (animation.EndsWith(mark, StringComparison.Ordinal)) return animation[..^mark.Length];
        return animation;
    }
}
