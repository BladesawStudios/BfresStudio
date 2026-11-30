using System.Numerics;

namespace BfresStudio.Import.Tests;

// A file another tool saved at a rate of its own gives the game's own frames wherever it was not changed.
public sealed class GltfFrameRateTests
{
    private const int Last = 29;

    private static ModelDocument Document(float rate = 30f)
    {
        ShapeData shape = new("tip", 0, [0, 0, 0, 1, 0, 0, 0, 1, 0], [], [], [0, 1, 2], Vector3.Zero, Vector3.One, Skin: new SkinData(1, [1, 1, 1], [1f, 1f, 1f]));
        BoneData[] bones = [new("root", -1, default, default, Vector3.One, default), new("arm", 0, Vector3.UnitX, default, Vector3.One, Vector3.UnitX)];
        return new ModelDocument("m.bfres", "", "", [new ModelData("m", [shape], [], bones)], []) { FramesPerSecond = rate };
    }

    // The root turns evenly; the arm swings too quickly for any rate below the game's to follow it.
    private static SkeletalClip Swing(Func<int, float>? added = null)
    {
        BoneTrack Track(string bone, Func<int, float> turn) => new(bone, false, false, Vector3.One, Vector4.Zero, Vector3.Zero,
            [new ChannelCurve(BoneChannel.RotationZ, CurveFit.Smooth([.. Enumerable.Range(0, Last + 1).Select(turn)], 1e-5f))]);
        return new SkeletalClip("swing", Last, false, [Track("root", f => 0.02f * f), Track("arm", f => 0.3f * MathF.Sin(0.8f * f) + (added?.Invoke(f) ?? 0f))]);
    }

    private static ImportedClip Resaved(SkeletalClip written, SkeletalClip game, float saved, float rate = 30f)
    {
        byte[] glb = ResavedGlb.At(GltfExporter.Write(Document(rate), 0, [written]).Bytes, saved);
        return Assert.Single(GltfImporter.Read(glb, "back.glb", Document(rate), 0, (_, _) => game).Clips);
    }

    private static float Arm(SkeletalClip clip, int frame) => clip.Tracks.Single(t => t.Bone == "arm").Channels.Single(c => c.Channel == BoneChannel.RotationZ).Curve.At(frame);

    [Theory]
    [InlineData(30f, 24f)]
    [InlineData(30f, 25f)]
    [InlineData(30f, 60f)]
    [InlineData(60f, 24f)]
    [InlineData(60f, 30f)]
    public void AClipSavedAtAnotherRateIsStillTheGamesOwn(float rate, float saved)
    {
        SkeletalClip game = Swing();
        ImportedClip back = Resaved(game, game, saved, rate);
        Assert.True(back.Unchanged);
        Assert.Same(game, back.Clip);
    }

    [Theory]
    [InlineData(24f)]
    [InlineData(60f)]
    public void OnlyTheStretchThatDiffersComesFromTheFile(float saved)
    {
        SkeletalClip game = Swing(), edited = Swing(f => f is >= 12 and <= 20 ? 0.5f : 0f);
        ImportedClip back = Resaved(edited, game, saved);
        Assert.False(back.Unchanged);
        SkeletalClip read = Assert.IsType<SkeletalClip>(back.Clip);
        Assert.Equal(Last, read.FrameCount);
        Assert.Same(game.Tracks[0], read.Tracks.Single(t => t.Bone == "root"));
        Assert.All(Enumerable.Range(0, 10).Concat(Enumerable.Range(23, 7)), f => Assert.Equal(Arm(game, f), Arm(read, f), 5e-4f));
        Assert.InRange(Arm(read, 16) - Arm(game, 16), 0.35f, 0.65f);
    }

    // Blender turns straight from the numbers of one key to the next, which is far from an even turn where the keys are far apart in angle.
    [Fact]
    public void AFastSpinSavedAtAnotherRateIsStillTheGamesOwn()
    {
        SkeletalClip game = Swing(f => 1.3f * f);
        Assert.True(Resaved(game, game, 24f).Unchanged);
    }

    [Theory]
    // A still animation of 240 frames at 60 saved at 30, one of two frames saved at 24, and one of 30 frames cut to 28.
    [InlineData(60f, 240, new[] { 0f, 119f / 30f }, 240)]
    [InlineData(60f, 2, new[] { 0f }, 2)]
    [InlineData(30f, 30, new[] { 0f, 25f / 30f, 26f / 30f, 27f / 30f }, 28)]
    public void AnEndBesideTheGamesOwnIsTakenForIt(float rate, int game, float[] keys, int wanted) => Assert.Equal(wanted, new GltfTimeline(keys, rate).Count(game));

    // Times stored as floats tell a rate less exactly the later they are.
    [Fact]
    public void ALongAnimationEndsWhereTheGamesDoes() => Assert.Equal(2400, new GltfTimeline(Enumerable.Range(0, 1200).Select(k => k / 30f), 60f).Count(2400));

    [Fact]
    public void KeysFarApartAreHeldAgainstEveryFrame()
    {
        SkeletalClip game = Swing();
        ImportedClip back = Resaved(game, game, 30f / Last);
        Assert.False(back.Unchanged);
        Assert.Equal(Arm(game, Last) / 2f, Arm(Assert.IsType<SkeletalClip>(back.Clip), Last / 2), 0.02f);
    }

    // A visibility clip a frame shorter than the material clip of its name goes into an animation of its own.
    [Theory]
    [InlineData(24f, 12)]
    [InlineData(30f, 11)]
    [InlineData(60f, 12)]
    [InlineData(60f, 11)]
    public void ValuesSavedAtAnotherRateAreStillTheGamesOwn(float saved, int length)
    {
        ModelDocument document = Document() with { Models = [Document().Models[0] with { Materials = [new MaterialData("Mt_Body", "", "", [], [], 0, 0, Params: [new("const_color0", Vector4.One), new("tex_srt0", new Vector4(1, 1, 0, 0))], Turns: [new("tex_srt0", 0)], Modes: [new("tex_srt0", 0)])] }] };
        MaterialClip flash = GltfAnimationTests.Flash();
        VisibilityClip blink = new("open", length, false, [new BoneVisibilityTrack("arm", CurveFit.Stepped([.. Enumerable.Range(0, length + 1).Select(f => f == 7 ? 0f : 1f)]))]);
        byte[] glb = ResavedGlb.At(GltfExporter.Write(document, 0, [flash, blink]).Bytes, saved);
        AnimationImport import = GltfImporter.Read(glb, "back.glb", document, 0, (_, family) => family == ClipKind.BoneVisibility ? blink : family == ClipKind.Material ? flash : null);
        Assert.Equal(2, import.Clips.Count);
        Assert.All(import.Clips, c => Assert.True(c.Unchanged, c.Clip.Kind.ToString()));
    }

    [Fact]
    public void APlayingClipMovesAtTheRateOfItsGame()
    {
        Playback playback = new();
        playback.Play(Swing());
        playback.Advance(0.25f, 60f);
        Assert.Equal(15f, playback.Frame, 1e-4f);
    }
}
