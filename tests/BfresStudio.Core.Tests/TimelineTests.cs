namespace BfresStudio.Core.Tests;

public sealed class TimelineTests
{
    private static Curve Steps(params (float Frame, float Value)[] keys) => new(CurveShape.Step, [.. keys.Select(k => CurveKey.Smooth(k.Frame, k.Value))]);

    // Two textures over four frames, the last of them first shown at frame 3.
    private static MaterialClip Blink(bool loop, Curve texture) =>
        new("blink", 3, loop, [new MaterialTrack("eye", [], [new PatternTrack("albedo", texture)])]) { Textures = ["open", "half", "shut"] };

    [Theory]
    [InlineData(false, 3f, 2f, 4)]
    [InlineData(true, 3f, 2f, 4)]
    [InlineData(true, 3f, 0f, 3)]
    [InlineData(false, 2f, 2f, 3)]
    public void AValueFirstReachedAtTheLastFrameGetsAFrameOfItsOwn(bool loop, float lastKey, float lastValue, int length) =>
        Assert.Equal(length, Blink(loop, Steps((0, 0), (1, 1), (lastKey, lastValue))).Length);

    [Fact]
    public void AClipThatGoesBetweenItsKeysRunsToItsLastFrame()
    {
        Curve angle = new(CurveShape.Linear, [CurveKey.Smooth(0, 0), CurveKey.Smooth(10, 1)]);
        Assert.Equal(10, new SkeletalClip("turn", 10, false, [new BoneTrack("root", false, false, null, null, null, [new ChannelCurve(BoneChannel.RotationZ, angle)])]).Length);
    }

    [Fact]
    public void OnlyAClipThatHoldsEveryValueIsStepped()
    {
        Assert.True(Blink(false, Steps((0, 0), (3, 2))).Stepped);
        Assert.False(Blink(false, new Curve(CurveShape.Linear, [CurveKey.Smooth(0, 0), CurveKey.Smooth(3, 2)])).Stepped);
    }

    [Fact]
    public void PlaybackStaysOnTheLastFrameForItsTime()
    {
        Playback playback = new();
        playback.Play(Blink(false, Steps((0, 0), (3, 2))));
        playback.Advance(3.5f / Playback.FramesPerSecond);
        Assert.True(playback.Playing);
        Assert.Equal(3f, playback.Sample()[0].Frame);
        playback.Advance(1f);
        Assert.False(playback.Playing);
        playback.Step(-1);
        Assert.Equal(2f, playback.Frame);
        playback.Step(1);
        playback.Step(1);
        Assert.Equal(0f, playback.Frame);
    }
}
