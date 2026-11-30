namespace BfresStudio;

/// <summary>A stretch of frames a track holds one value over, and what that value is called.</summary>
/// <remarks><see cref="End"/> is the frame the next stretch starts at.</remarks>
public sealed record TimelineSpan(float Start, float End, string Text);

/// <summary>One line of a timeline: what it is of, the frames it is keyed at, and the stretches it holds values over.</summary>
/// <remarks>A track that holds its values has <see cref="Spans"/> and one that goes between them <see cref="Keys"/>. A <see cref="Heading"/> only names the clip whose lines follow it.</remarks>
public sealed record TimelineRow(string Label, IReadOnlyList<float> Keys, IReadOnlyList<TimelineSpan> Spans, bool Heading = false);

/// <summary>Lays out what playing clips animate as the lines of a timeline.</summary>
/// <remarks>
/// A skeleton has a line for each bone, those that move first. A material has one for each sampler whose texture changes, naming the textures, one for each shader parameter and one for whether it is drawn.
/// Where several clips play, each one's lines follow a heading with its name.
/// </remarks>
public static class TimelineRows
{
    public static IReadOnlyList<TimelineRow> Of(IReadOnlyList<AnimationClip> clips) =>
        [.. clips.SelectMany(clip => clips.Count > 1 ? Lines(clip).Prepend(new TimelineRow(clip.Name, [], [], true)) : Lines(clip))];

    private static IEnumerable<TimelineRow> Lines(AnimationClip clip) => clip switch
    {
        SkeletalClip skeletal => skeletal.Tracks.Select(t => Bone(clip, t)).OrderBy(r => r.Keys.Count == 0),
        MaterialClip material => material.Tracks.SelectMany(t => Material(material, t)),
        VisibilityClip visibility => visibility.Tracks.Select(t => Seen(clip, t.Bone, t.Visible)),
        _ => [],
    };

    private static TimelineRow Bone(AnimationClip clip, BoneTrack track) =>
        Keyed(clip, track.Bone, track.Channels.SelectMany(c => c.Curve.Keys.Select(k => k.Frame)).Concat(track.Turn?.Keys.Select(k => k.Frame) ?? []));

    private static IEnumerable<TimelineRow> Material(MaterialClip clip, MaterialTrack track)
    {
        foreach (PatternTrack pattern in track.Patterns)
            yield return Held(clip, $"{track.Material} · {pattern.Sampler}", pattern.Texture, value => Texture(clip, value));
        foreach (ParamTrack param in track.Params)
            yield return Keyed(clip, $"{track.Material} · {param.Param}", param.Curves.SelectMany(c => c.Curve.Keys.Select(k => k.Frame)));
        if (track.Visibility is { } visibility) yield return Seen(clip, track.Material, visibility);
    }

    private static string Texture(MaterialClip clip, float value)
    {
        int index = (int)MathF.Round(value);
        return index >= 0 && index < clip.Textures.Count ? clip.Textures[index] : $"texture {index}";
    }

    private static TimelineRow Seen(AnimationClip clip, string name, Curve visible) => Held(clip, $"{name} · visible", visible, value => value >= 0.5f ? "Shown" : "Hidden");

    private static TimelineRow Keyed(AnimationClip clip, string label, IEnumerable<float> frames) =>
        new(label, [.. frames.Where(f => f >= 0f && f <= clip.FrameCount).Distinct().Order()], []);

    // The curve is read at whole frames, and frames in a row that give the same name make one stretch.
    private static TimelineRow Held(AnimationClip clip, string label, Curve curve, Func<float, string> name)
    {
        List<TimelineSpan> spans = [];
        for (int frame = 0; frame <= clip.FrameCount; frame++)
        {
            string text = name(curve.At(frame));
            if (spans.Count > 0 && spans[^1].Text == text) continue;
            if (spans.Count > 0) spans[^1] = spans[^1] with { End = frame };
            spans.Add(new TimelineSpan(frame, clip.Length, text));
        }

        // A value first reached where the clip ends takes up no time.
        spans.RemoveAll(s => s.End <= s.Start && clip.Length > 0);
        return new TimelineRow(label, [], spans);
    }
}
