using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>Makes a file's bone visibility animation of a visibility clip.</summary>
/// <remarks>
/// Where it takes the place of one, the bones that one named keep their order and names, and its path and user data are kept. Every bone has the value it starts with, and one that changes has a curve too.
/// </remarks>
internal static class VisibilityAnimWriter
{
    private const ushort Baked = 1, Looping = 4;

    public static VisibilityAnim Write(VisibilityClip clip, VisibilityAnim? old, bool switch2, IReadOnlyDictionary<ulong, string>? names)
    {
        List<string> before = old?.Names ?? [];
        BoneVisibilityTrack[] tracks = [.. MaterialAnimWriter.InOrder(clip.Tracks, t => t.Bone, before, n => BfresImporter.Named(n, names))];
        List<AnimCurve> curves = [];
        for (int i = 0; i < tracks.Length; i++)
        {
            Curve visible = tracks[i].Visible;
            if (visible.Keys.Any(k => k.Value >= 0.5f != visible.Keys[0].Value >= 0.5f)) curves.Add(CurveWriter.Bool(visible, (uint)i, switch2));
        }

        return new VisibilityAnim
        {
            Name = old?.Name ?? clip.Name, Path = old?.Path ?? "", Flags = (ushort)((old?.Flags ?? 0) & ~(Baked | Looping) | (clip.Loop ? Looping : 0)),
            Pad = old?.Pad ?? 0, Spare = old?.Spare ?? 0, FrameCount = clip.FrameCount, BakedSize = 0, Curves = curves,
            Names = [.. tracks.Select(t => before.FirstOrDefault(n => BfresImporter.Named(n, names) == t.Bone) ?? t.Bone)],
            BaseData = [.. tracks.Select(t => t.Visible.IsOn(0f))],
            BindIndices = [.. Enumerable.Repeat(ushort.MaxValue, tracks.Length)], UserData = old?.UserData ?? new(),
        };
    }
}
