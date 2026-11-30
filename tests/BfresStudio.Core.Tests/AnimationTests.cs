using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class AnimationTests
{
    // A root at the origin and a child one unit along X from it, and a triangle that follows the child.
    private static ModelDocument Document()
    {
        BoneData root = new("root", -1, default, default, Vector3.One, default), arm = new("arm", 0, Vector3.UnitX, default, Vector3.One, Vector3.UnitX);
        ShapeData shape = new("tip", 0, [2, 0, 0, 2, 1, 0, 3, 0, 0], [], [], [0, 1, 2], new Vector3(2, 0, 0), new Vector3(3, 1, 0), Skin: new SkinData(1, [1, 1, 1], [1f, 1f, 1f]));
        return new ModelDocument("Player.bfres", "", "", [new ModelData("m", [shape], [], [root, arm])], []);
    }

    // Turns the root a quarter about Z over ten frames.
    private static SkeletalClip Quarter(string name = "turn")
    {
        Curve angle = new(CurveShape.Linear, [CurveKey.Smooth(0, 0), CurveKey.Smooth(10, MathF.PI / 2f)]);
        BoneTrack root = new("root", false, false, null, null, null, [new ChannelCurve(BoneChannel.RotationZ, angle)]);
        return new SkeletalClip(name, 10, true, [root]);
    }

    private static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");

    [Fact]
    public void ClipsAnEditTakesFromTheOpenFileStopAndOthersPlayOn()
    {
        SkeletalClip own = Quarter(), listed = Quarter("other");
        VisibilityClip shown = new("shown", 1, false, []);
        ModelDocument with = Document() with { Animations = [own, shown] }, without = with with { Animations = [shown] };
        AnimationState state = new();
        state.Playback.Play(listed);
        state.Playback.Play(shown, add: true);
        state.Follow(with, without);
        Assert.Equal(2, state.Playback.Layers.Count);
        state.Playback.Play(own);
        state.Follow(with, without);
        Assert.Same(shown, Assert.Single(state.Playback.Layers).Clip);
    }

    [Theory]
    [InlineData(CurveShape.Step, 2f)]
    [InlineData(CurveShape.Linear, 3f)]
    [InlineData(CurveShape.Cubic, 3f)]
    public void CurveGoesBetweenKeysAsItsShapeSays(CurveShape shape, float halfway)
    {
        Curve curve = new(shape, [CurveKey.Smooth(0, 2), CurveKey.Smooth(4, 4)]);
        Assert.Equal(halfway, curve.At(2), 4);
        Assert.Equal(2f, curve.At(-1));
        Assert.Equal(4f, curve.At(9));
    }

    [Theory]
    [InlineData(CurveWrap.Repeat, 3f)]
    [InlineData(CurveWrap.Mirror, 5f)]
    [InlineData(CurveWrap.RelativeRepeat, 7f)]
    public void CurveWrapsPastItsLastKey(CurveWrap wrap, float value)
    {
        Curve curve = new(CurveShape.Linear, [CurveKey.Smooth(0, 2), CurveKey.Smooth(4, 6)], After: wrap);
        Assert.Equal(value, curve.At(5), 4);
    }

    [Fact]
    public void PoseCarriesChildrenAndVertices()
    {
        ModelDocument document = Document();
        PosedFrame pose = PosedFrame.Of(document, Quarter(), 10)!;
        Near(Vector3.UnitY, pose.Models[0]!.Bones[1].Translation);
        ShapeData moved = PosedDocument.Whole(document, pose).Models[0].Shapes[0];
        Near(new Vector3(0, 2, 0), new Vector3(moved.Positions[0], moved.Positions[1], moved.Positions[2]));
        Near(Vector3.UnitY, PosedDocument.Bones(document, pose).Models[0].Skeleton[1].Head);
    }

    [Fact]
    public void PoseAtTheBindValuesMovesNothing()
    {
        PosedModel pose = PosedFrame.Of(Document(), Quarter(), 0)!.Models[0]!;
        Assert.All(pose.Skin, skin => Near(new Vector3(2, 3, 4), Vector3.Transform(new Vector3(2, 3, 4), skin)));
    }

    [Fact]
    public void ClipForAnotherSkeletonGivesNoPose()
    {
        SkeletalClip other = new("other", 10, false, [new BoneTrack("tail", false, false, null, null, null, [])]);
        Assert.Null(PosedFrame.Of(Document(), other, 5));
    }

    [Fact]
    public void LoopingPlaybackWrapsAndOtherPlaybackStops()
    {
        Playback playback = new();
        playback.Play(Quarter());
        playback.Advance(12f / Playback.FramesPerSecond);
        Assert.Equal(2f, playback.Frame, 3);
        playback.Loop = false;
        playback.Advance(1f);
        Assert.Equal(10f, playback.Frame);
        Assert.False(playback.Playing);
        playback.Toggle();
        Assert.Equal(0f, playback.Frame);
    }

    [Fact]
    public void SteppingGoesToWholeFramesAndRound()
    {
        Playback playback = new();
        playback.Play(Quarter());
        playback.Advance(1.5f / Playback.FramesPerSecond);
        playback.Step(1);
        Assert.Equal(2f, playback.Frame);
        Assert.False(playback.Playing);
        playback.Seek(0);
        playback.Step(-1);
        Assert.Equal(10f, playback.Frame);
    }

    [Fact]
    public void SearchListsWhatFitsAndWhateverWasOpened()
    {
        AnimationEntry Entry(string path, string bone) => AnimationEntry.Of(path, 0, 0, [("clip", 10, false, ClipKind.Skeletal, new[] { bone })]);
        AnimationEntry[] entries = [Entry("Crate_Animation.bfres", "root"), Entry("Player_Animation.bfres", "arm"), Entry("Fish.bfres", "fin")];
        var found = AnimationSearch.Find(entries, Document(), scope: ClipScope.Fitting);
        Assert.Equal(["Player_Animation.bfres", "Crate_Animation.bfres"], found.Select(f => f.Entry.Path));
        var opened = AnimationSearch.Find(entries, Document(), scope: ClipScope.Fitting, opened: path => path == "Fish.bfres");
        Assert.Equal("Fish.bfres", opened[0].Entry.Path);
        Assert.Equal(3, opened.Count);
    }

    [Fact]
    public void ClosingGoesBackToTheBindPose()
    {
        AnimationState state = new();
        ModelDocument document = Document();
        state.Playback.Play(Quarter());
        Assert.Same(state.Pose(document), state.Pose(document));
        state.Close();
        Assert.Null(state.Pose(document));
    }
}
