using System.Numerics;
using BfresSharp;
using BfresSharp.Container;
using BfresSharp.Model;

namespace BfresStudio.Import.Tests;

public sealed class AnimationWriterTests
{
    private static Curve Cubic => new(CurveShape.Cubic, [CurveKey.Smooth(0, 1, 0.5f), CurveKey.Smooth(4, 3, 0), CurveKey.Smooth(10, -2, -0.25f)]);

    private static Curve Steps => new(CurveShape.Step, [CurveKey.Smooth(0, 1), CurveKey.Smooth(3, 0), CurveKey.Smooth(7, 1)]);

    private static Curve Counting => new(CurveShape.Step, [CurveKey.Smooth(0, 0), CurveKey.Smooth(5, 1)]);

    private static SkeletalClip Skeletal(string name = "walk") => new(name, 10, true,
        [new BoneTrack("hip", false, false, Vector3.One, Vector4.Zero, new Vector3(0, 2, 0), [new ChannelCurve(BoneChannel.PositionX, Cubic), new ChannelCurve(BoneChannel.RotationZ, Cubic)])]);

    private static MaterialClip Material() => new("glow", 10, false,
        [new MaterialTrack("Mt", [new ParamTrack("const_color0", [new ParamCurve(0, Cubic), new ParamCurve(8, Curve.Constant(4))]), new ParamTrack("tex_srt0", [new ParamCurve(0, Counting, true), new ParamCurve(16, Cubic)])],
            [new PatternTrack("_a0", Counting)], Steps)]) { Textures = ["Open", "Shut"] };

    private static VisibilityClip Visibility() => new("hide", 10, true, [new BoneVisibilityTrack("lid", Steps)]);

    private static IReadOnlyList<AnimationClip> Written(ResFile file) => AnimationReader.Clips(BfresFile.Read(BfresFile.Write(file)), null);

    private static void Same(Curve expected, Curve actual) =>
        Assert.All(Enumerable.Range(0, 21).Select(half => half / 2f), frame => Assert.Equal(expected.At(frame), actual.At(frame), 3e-3f));

    [Theory]
    [InlineData(BfresPlatform.Switch)]
    [InlineData(BfresPlatform.Switch2)]
    public void EveryFamilyReadsBackAsItWasWritten(BfresPlatform platform)
    {
        ResFile file = new() { Platform = platform };
        foreach (AnimationClip clip in new AnimationClip[] { Skeletal(), Material(), Visibility() }) AnimationWriter.Put(file, clip, BoneScaling.Standard, null);
        IReadOnlyList<AnimationClip> back = Written(file);

        SkeletalClip walk = Assert.Single(back.OfType<SkeletalClip>());
        Assert.Equal(("walk", 10, true), (walk.Name, walk.FrameCount, walk.Loop));
        BoneTrack hip = Assert.Single(walk.Tracks);
        Assert.Equal(new Vector3(0, 2, 0), hip.Position);
        Assert.All(Skeletal().Tracks[0].Channels, c => Same(c.Curve, hip.Channels.Single(x => x.Channel == c.Channel).Curve));

        MaterialClip glow = Assert.Single(back.OfType<MaterialClip>());
        MaterialTrack track = Assert.Single(glow.Tracks);
        foreach (ParamTrack param in Material().Tracks[0].Params)
            foreach (ParamCurve curve in param.Curves)
            {
                ParamCurve read = track.Params.Single(p => p.Param == param.Param).Curves.Single(c => c.Offset == curve.Offset);
                Assert.Equal(curve.Integer, read.Integer);
                Same(curve.Curve, read.Curve);
            }

        Assert.Equal(["Open", "Shut"], new[] { 0f, 7f }.Select(f => glow.Textures[(int)Assert.Single(track.Patterns).Texture.At(f)]));
        Same(Steps, track.Visibility!);
        Same(Steps, Assert.Single(Assert.Single(back.OfType<VisibilityClip>()).Tracks).Visible);
    }

    [Fact]
    public void ABoneTurnedByOneQuaternionCurveIsMarkedAsTheGameMarksIt()
    {
        RotationCurve turn = new([new RotationKey(0, Quaternion.Identity), new RotationKey(10, Quaternion.CreateFromYawPitchRoll(1, 0, 0))]);
        SkeletalClip clip = new("turn", 10, false, [new BoneTrack("hip", true, false, Vector3.One, new Vector4(0, 0, 0, 1), Vector3.Zero, [], turn)]);
        ResFile file = new() { Platform = BfresPlatform.Switch2 };
        AnimationWriter.Put(file, clip, BoneScaling.Standard, null);
        var bone = Assert.Single(Assert.Single(file.SkeletalAnims.Values).BoneAnims);
        Assert.Equal(1u << 12, bone.Flags & 0xFFC0);
        Assert.Equal((3, 4, 7), (bone.BeginRotate, bone.BeginTranslate, bone.BeginBaseTranslate));
        Assert.NotNull(Assert.Single(Written(file).OfType<SkeletalClip>()).Tracks[0].Turn);
    }

    [Fact]
    public void AClipTakesThePlaceOfItsNameAndCanBeTakenOutAgain()
    {
        ResFile file = new() { Platform = BfresPlatform.Switch };
        foreach (string name in new[] { "walk", "run" }) AnimationWriter.Put(file, Skeletal(name), BoneScaling.Standard, null);
        (Action revert, Action reapply) = AnimationWriter.Put(file, Skeletal() with { FrameCount = 20 }, BoneScaling.Standard, null);
        Assert.Equal([("walk", 20), ("run", 10)], Written(file).Select(c => (c.Name, c.FrameCount)));
        revert();
        Assert.Equal([("walk", 10), ("run", 10)], Written(file).Select(c => (c.Name, c.FrameCount)));
        reapply();
        Assert.Equal(20, Written(file)[0].FrameCount);
    }
}
