namespace BfresStudio.UI;

/// <summary>The selected material's section for what the playing clips are doing to it: each number, texture and visibility a clip drives, as it is at this frame.</summary>
/// <remarks>The values are grouped under their clips in the order the clips are laid, so where two drive the same thing the lower one is what is drawn. Nothing is drawn when no playing clip names the material.</remarks>
internal sealed class AnimatedValues(StudioState state)
{
    public void Draw(MaterialData material)
    {
        (MaterialClip Clip, MaterialTrack Track, float Frame)[] driving =
        [
            .. state.Animations.Playback.Sample().SelectMany(l => l.Clip is MaterialClip clip
                ? clip.Tracks.Where(t => t.Material == material.Name).Take(1).Select(t => (clip, t, l.Frame))
                : []),
        ];
        if (driving.Length == 0) return;
        using Section section = Section.Begin("Animated");
        if (!section.Open) return;
        foreach (var (clip, track, frame) in driving)
        {
            GeneralPage.Dim(clip.Name);
            if (track.Visibility is { } visibility) Props.Value("Visible", visibility.IsOn(frame) ? "Yes" : "No");
            foreach (PatternTrack pattern in track.Patterns) Texture(clip, pattern, frame);
            foreach (ParamTrack param in track.Params) Param(material, param, frame);
        }
    }

    private static void Texture(MaterialClip clip, PatternTrack pattern, float frame)
    {
        int index = (int)MathF.Round(pattern.Texture.At(frame));
        Props.Clipped(pattern.Sampler, (uint)index < (uint)clip.Textures.Count ? clip.Textures[index] : $"texture {index}");
    }

    // A parameter the material does not list is said to be so, since the view then has nothing to change.
    private static void Param(MaterialData material, ParamTrack param, float frame)
    {
        bool listed = material.Params?.Any(p => p.Key == param.Param) == true;
        GeneralPage.Dim(listed ? param.Param : $"{param.Param} (not drawn)");
        foreach (ParamCurve curve in param.Curves)
        {
            float value = curve.Curve.At(frame);
            Props.Value($"  {param.Field(curve.Offset)}", curve.Integer ? $"{value:0}" : $"{value:0.####}");
        }
    }
}
