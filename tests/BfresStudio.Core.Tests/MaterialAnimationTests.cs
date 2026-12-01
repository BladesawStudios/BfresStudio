using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class MaterialAnimationTests
{
    // A model of one material, with a colour and a texture matrix, on a shape hung from the bone "lid".
    private static ModelDocument Document()
    {
        MaterialData material = new("Mt_Body", "", "", [], [new MaterialTexture("_a0", "Body_Alb")], 0, 0,
            Params: [new("const_color0", new Vector4(1, 1, 1, 1)), new("tex_srt0", new Vector4(1, 1, 0, 0))], Turns: [new("tex_srt0", 0)], Modes: [new("tex_srt0", 0)]);
        ShapeData shape = new("lid", 0, [0, 0, 0, 1, 0, 0, 0, 1, 0], [], [], [0, 1, 2], Vector3.Zero, Vector3.One, Bone: 1);
        BoneData root = new("root", -1, default, default, Vector3.One, default), lid = new("lid", 0, default, default, Vector3.One, default);
        return new ModelDocument("Chest.bfres", "", "", [new ModelData("m", [shape], [material], [root, lid])], [], [Picture("Body_Alb"), Picture("Body_Alb.1")]);
    }

    private static TextureImage Picture(string name) => new(name, 1, 1, PixelEncoding.Rgba8, [new byte[4]], 0);

    private static Curve Ramp(float from, float to, int frames = 10) => new(CurveShape.Linear, [CurveKey.Smooth(0, from), CurveKey.Smooth(frames, to)]);

    private static MaterialClip Clip(string name, MaterialTrack track, int frames = 10, bool loop = true) => new(name, frames, loop, [track]);

    private static MaterialClip Colour(string name = "flash", int frames = 10, bool loop = true) =>
        Clip(name, new MaterialTrack("Mt_Body", [new ParamTrack("const_color0", [new ParamCurve(4, Ramp(1, 0, frames))])], []), frames, loop);

    private static MaterialClip Scroll() => Clip("scroll", new MaterialTrack("Mt_Body", [new ParamTrack("tex_srt0", [new ParamCurve(16, Ramp(0, 1))])], []));

    private static MaterialClip Blink(params string[] textures) =>
        Clip("blink", new MaterialTrack("Mt_Body", [], [new PatternTrack("_a0", Curve.Constant(0))])) with { Textures = textures };

    private static void Near(Vector2 expected, Vector2 actual) => Assert.True(Vector2.Distance(expected, actual) < 1e-5f, $"expected {expected}, got {actual}");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void APlainTextureMatrixChangesNothing(int mode) => Assert.Equal(Matrix3x2.Identity, TextureMatrix.Of(mode, Vector2.One, 0, Vector2.Zero));

    [Fact]
    public void ATextureMatrixTurnsAboutTheMiddle()
    {
        Matrix3x2 turned = TextureMatrix.Of(0, Vector2.One, MathF.PI / 2f, Vector2.Zero);
        Near(new Vector2(0.5f), Vector2.Transform(new Vector2(0.5f), turned));
        Near(new Vector2(0.5f, 0f), Vector2.Transform(new Vector2(1f, 0.5f), turned));
    }

    [Fact]
    public void MayaShiftsAgainstTheFirstCoordinateAndWithTheSecond()
    {
        Matrix3x2 shifted = TextureMatrix.Of(0, new Vector2(2, 2), 0, new Vector2(0.25f, 0.5f));
        Near(new Vector2(-0.5f, 0f), Vector2.Transform(Vector2.Zero, shifted));
    }

    [Fact]
    public void CurvesDriveTheNumbersAtTheirBytes()
    {
        ModelDocument document = Document();
        PosedFrame pose = PosedFrame.Of(document, [(Colour(), 5f), (Scroll(), 5f)])!;
        MaterialData material = pose.Materials[new MaterialSelection(0, 0)];
        Assert.Equal(new Vector4(1, 0.5f, 1, 1), material.Params![0].Value);
        Assert.Equal(new Vector4(1, 1, 0.5f, 0), material.Params[1].Value);
        Assert.Equal(new Vector4(1, 1, 1, 1), document.Models[0].Materials[0].Params![0].Value);
        Assert.All(pose.Models, Assert.Null);
    }

    [Fact]
    public void APatternSwapsOnlyToATextureThereIsAPictureOf()
    {
        MaterialData Posed(MaterialClip clip) => PosedFrame.Of(Document(), clip, 0)!.Materials[new MaterialSelection(0, 0)];
        Assert.Equal("Body_Alb.1", Posed(Blink("Body_Alb.1")).Textures[0].Texture);
        Assert.Equal("Body_Alb", Posed(Blink("Missing")).Textures[0].Texture);
        MaterialClip brought = Blink("Elsewhere") with { Images = [Picture("Elsewhere")] };
        Assert.Equal("Elsewhere", Posed(brought).Textures[0].Texture);
        Assert.Equal("Elsewhere", PosedFrame.Of(Document(), brought, 0)!.Images.Single().Name);
    }

    [Fact]
    public void MaterialVisibilityOverrulesTheFile()
    {
        MaterialSelection body = new(0, 0);
        PosedFrame Posed(float seen) => PosedFrame.Of(Document(), Clip("vis", new MaterialTrack("Mt_Body", [], [], Curve.Constant(seen))), 0)!;
        Assert.Contains(body, Posed(0).HiddenMaterials(new HashSet<MaterialSelection>()));
        Assert.DoesNotContain(body, Posed(1).HiddenMaterials(new HashSet<MaterialSelection> { body }));
    }

    [Fact]
    public void ABoneOutOfSightTakesItsShapesAndNoOthers()
    {
        PosedFrame? Posed(string bone, float seen) => PosedFrame.Of(Document(), new VisibilityClip("vis", 1, false, [new BoneVisibilityTrack(bone, Curve.Constant(seen))]), 0);
        Assert.Equal([new ShapeSelection(0, 0)], Posed("lid", 0)!.HiddenShapes(null)!);
        Assert.Empty(Posed("root", 0)!.Unseen);
        Assert.Empty(Posed("lid", 1)!.Unseen);
        Assert.Null(Posed("tail", 0));
    }

    [Fact]
    public void AMaterialClipForOtherMaterialsGivesNoPose() =>
        Assert.Null(PosedFrame.Of(Document(), Clip("other", new MaterialTrack("Mt_Other", [], [], Curve.Constant(0))), 0));

    [Fact]
    public void AClipIsOfTheOneKindItHoldsOrOfAll()
    {
        Assert.Equal(ClipKind.ShaderParameter, Colour().Kind);
        Assert.Equal(ClipKind.TextureMatrix, Scroll().Kind);
        Assert.Equal(ClipKind.TexturePattern, Blink("a").Kind);
        MaterialTrack both = new("Mt_Body", Colour().Tracks[0].Params, [], Curve.Constant(1));
        Assert.Equal(ClipKind.Material, Clip("both", both).Kind);
    }

    [Fact]
    public void AClipTakesThePlaceOfItsKindUnlessAdded()
    {
        Playback playback = new();
        playback.Play(Colour("a"));
        playback.Play(Scroll());
        playback.Play(Colour("b"));
        Assert.Equal(["scroll", "b"], playback.Layers.Select(l => l.Clip.Name));
        playback.Play(Colour("c"), add: true);
        Assert.Equal(["scroll", "b", "c"], playback.Layers.Select(l => l.Clip.Name));
    }

    [Fact]
    public void OnlyOneSkeletonClipPlays()
    {
        Playback playback = new();
        playback.Play(new SkeletalClip("walk", 10, true, []));
        playback.Play(new SkeletalClip("run", 10, true, []), add: true);
        Assert.Equal(["run"], playback.Layers.Select(l => l.Clip.Name));
    }

    [Fact]
    public void EachLayerKeepsItsOwnLength()
    {
        Playback playback = new();
        playback.Play(Colour("short", 4));
        playback.Play(Colour("once", 8, loop: false), add: true);
        playback.Play(Colour("long", 20), add: true);
        playback.Advance(9f / Playback.FramesPerSecond);
        float[] frames = [.. playback.Sample().Select(s => s.Frame)];
        Assert.Equal(1f, frames[0], 3);
        Assert.Equal(8f, frames[1], 3);
        Assert.Equal(9f, frames[2], 3);
    }

    [Fact]
    public void AClipOfNoLengthLeavesTheTimelineToOneThatHasSome()
    {
        Playback playback = new();
        playback.Play(Colour("moving"));
        playback.Play(Blink("a") with { FrameCount = 0 });
        Assert.Equal("moving", playback.Clip!.Name);
        Assert.True(playback.Playing);
        playback.Remove(playback.Layers[0]);
        Assert.Equal("blink", playback.Clip!.Name);
        Assert.False(playback.Playing);
    }

    [Fact]
    public void RemovingTheLastClipLeavesTheModelAsItIs()
    {
        AnimationState state = new();
        ModelDocument document = Document();
        state.Playback.Play(Colour());
        PosedFrame? posed = state.Pose(document);
        Assert.Same(posed, state.Pose(document));
        state.Playback.Advance(0.1f);
        Assert.NotSame(posed, state.Pose(document));
        state.Remove(state.Playback.Layers[0]);
        Assert.Null(state.Pose(document));
    }

    [Fact]
    public void SearchJudgesAClipByWhatItsKindMoves()
    {
        AnimationEntry entry = AnimationEntry.Of("Chest.anim.bfres", 0, 0,
        [
            ("open", 10, false, ClipKind.Skeletal, new[] { "lid" }),
            ("glow", 10, true, ClipKind.ShaderParameter, new[] { "Mt_Body" }),
            ("other", 10, true, ClipKind.ShaderParameter, new[] { "lid" }),
        ]);
        IEnumerable<string> Found(ClipKind? kind = null) => AnimationSearch.Find([entry], Document(), scope: ClipScope.Fitting, kind: kind).SelectMany(f => f.Clips).Select(c => c.Name);
        Assert.Equal(["open", "glow"], Found());
        Assert.Equal(["glow"], Found(ClipKind.ShaderParameter));
    }

    [Fact]
    public void TheModelsOwnFileAndItsNamesakeListMaterialClipsForOtherVariantsToo()
    {
        static AnimationEntry Entry(string path) => AnimationEntry.Of(path, 0, 0,
        [
            ("shared", 10, true, ClipKind.ShaderParameter, new[] { "Mt_Body", "Mt_Rim", "Mt_Lid" }),
            ("foreign", 10, true, ClipKind.ShaderParameter, new[] { "Mt_Rim" }),
        ]);
        IEnumerable<string> Found(string path) => AnimationSearch.Find([Entry(path)], Document(), scope: ClipScope.Fitting).SelectMany(f => f.Clips).Select(c => c.Name);
        Assert.Equal(["shared"], Found("Chest.anim.bfres"));
        Assert.Empty(Found("Crate.anim.bfres"));
        Assert.Equal(["shared", "foreign"], Found("Chest.bfres"));
    }

    [Fact]
    public void APoseIsToldByNamesForARendererThatPreparedTheModel()
    {
        ModelDocument document = Document();
        MaterialData first = document.Models[0].Materials[0];
        var clip = new MaterialClip("clip", 10, false,
            [new MaterialTrack(first.Name, [new ParamTrack("absent", [new ParamCurve(4, Curve.Constant(2f)), new ParamCurve(0, Curve.Constant(3f), Integer: true)])], [], Curve.Constant(0f))]);
        NamedPose pose = NamedPose.Of(document, PosedFrame.Of(document, clip, 0)!, 0);
        Assert.Equal([new NamedWrite(first.Name, "absent", 4, BitConverter.SingleToUInt32Bits(2f)), new NamedWrite(first.Name, "absent", 0, 3u)], pose.Values);
        Assert.Equal([new KeyValuePair<string, bool>(first.Name, false)], pose.Visibility);
        Assert.Empty(pose.Textures);
    }

    [Fact]
    public void APatternSwapNamesTheShaderSamplersTheMaterialAssigns()
    {
        MaterialData file = new("Mt", "", "", [], [new MaterialTexture("_a0", "first")], 0, 0, SamplerAssigns: [new("_albedo", "_a0"), new("_shade", "_a0")]);
        ModelDocument document = Document() with { Models = [Document().Models[0] with { Materials = [file] }] };
        PosedFrame frame = new([null]) { Materials = new Dictionary<MaterialSelection, MaterialData> { [new(0, 0)] = file with { Textures = [new MaterialTexture("_a0", "second")] } } };
        Assert.Equal([new NamedSwap("Mt", "_albedo", "second"), new NamedSwap("Mt", "_shade", "second")], NamedPose.Of(document, frame, 0).Textures);
    }

    [Fact]
    public void ABreathOfTheWildAlbedoTakesItsTextureMatrix()
    {
        MaterialData material = Document().Models[0].Materials[0] with
        {
            Options = [new("uking_texture0_texcoord", "1"), new("uking_texcoord1_mapping", "1"), new("uking_texcoord1_srt", "0")],
            Params = [new("tex_srt0", new Vector4(2, 2, 0, 0))],
        };
        Assert.Equal(new SurfaceMap("Body_Alb", Uv: 1) { Transform = TextureMatrix.Of(0, new Vector2(2, 2), 0, Vector2.Zero) }, AlbedoLayout.Of(material));
        Assert.Equal(new SurfaceMap("Body_Alb"), AlbedoLayout.Of(material with { Options = [] }));
    }
}
