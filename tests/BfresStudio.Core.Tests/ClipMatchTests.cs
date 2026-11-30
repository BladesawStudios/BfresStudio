namespace BfresStudio.Core.Tests;

public sealed class ClipMatchTests
{
    private static Curve Ramp(float to) => new(CurveShape.Linear, [CurveKey.Smooth(0, 0), CurveKey.Smooth(10, to)]);

    // A clip that shows one texture and then another, listed in the order given.
    private static MaterialClip Blink(string[] textures, float open, float shut, float colour = 1f) => new("blink", 10, true,
    [
        new MaterialTrack("Mt_Eye", [new ParamTrack("const_color0", [new ParamCurve(0, Ramp(colour))])],
            [new PatternTrack("_a0", new Curve(CurveShape.Step, [CurveKey.Smooth(0, open), CurveKey.Smooth(5, shut)]))]),
        new MaterialTrack("Mt_Skin", [], []),
    ]) { Textures = textures };

    [Fact]
    public void TheOrderOfTracksAndOfTextureNamesDoesNotMatter()
    {
        MaterialClip one = Blink(["Open", "Shut"], 0, 1), other = Blink(["Shut", "Open"], 1, 0);
        Assert.True(ClipMatch.Same(one, other with { Tracks = [.. other.Tracks.Reverse()] }));
    }

    [Fact]
    public void AnotherTextureOrAnotherKeyMakesAnotherClip()
    {
        MaterialClip one = Blink(["Open", "Shut"], 0, 1);
        Assert.False(ClipMatch.Same(one, Blink(["Open", "Shut"], 1, 0)));
        Assert.False(ClipMatch.Same(one, Blink(["Open", "Shut"], 0, 1, 0.5f)));
        Assert.False(ClipMatch.Same(one, one with { Loop = false }));
    }
}
