namespace BfresStudio.UI;

/// <summary>Where along a timeline each frame of a clip stands.</summary>
/// <remarks>
/// The width covers the clip's whole <see cref="AnimationClip.Length"/>. Where a clip holds its values from frame to frame, or its length runs past the last frame, a frame is the stretch up to the next
/// and a point belongs to the frame whose stretch it is in (<see cref="Stretches"/>); otherwise frames are points and it belongs to the nearest.
/// </remarks>
internal readonly record struct TimelineScale(float Left, float Width, int Last, int Length, bool Stretches)
{
    public static TimelineScale Of(AnimationClip clip, float left, float width) => new(left, width, clip.FrameCount, clip.Length, clip.Stepped || clip.Length > clip.FrameCount);

    public float PerFrame => Width / Math.Max(Length, 1);

    public float X(float frame) => Left + Math.Clamp(frame, 0f, Math.Max(Length, 1)) * PerFrame;

    public float FrameAt(float x)
    {
        float frame = (x - Left) / PerFrame;
        return Math.Clamp(Stretches ? MathF.Floor(frame) : MathF.Round(frame), 0f, Last);
    }

    // The number a playhead at a frame bears.
    public int Number(float frame) => (int)(Stretches ? MathF.Floor(Math.Min(frame, Last)) : MathF.Round(frame));
}
