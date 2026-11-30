using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

namespace BfresStudio.Import.Tests;

public sealed class GltfAnimationTests
{
    // A model of one material, with a colour and a texture matrix, on a triangle that follows the bone "lid".
    private static ModelDocument Document()
    {
        MaterialData material = new("Mt_Body", "", "", [], [new MaterialTexture("_a0", "Body_Alb")], 0, 0,
            Params: [new("const_color0", new Vector4(1, 1, 1, 1)), new("tex_srt0", new Vector4(1, 1, 0, 0))], Turns: [new("tex_srt0", 0)], Modes: [new("tex_srt0", 0)]);
        ShapeData shape = new("lid", 0, [0, 0, 0, 1, 0, 0, 0, 1, 0], [], [], [0, 1, 2], Vector3.Zero, Vector3.One, Skin: new SkinData(1, [1, 1, 1], [1f, 1f, 1f]));
        BoneData root = new("root", -1, default, default, Vector3.One, default), lid = new("lid", 0, Vector3.UnitY, default, Vector3.One, Vector3.UnitY);
        return new ModelDocument("Chest.bfres", "", "", [new ModelData("m", [shape], [material], [root, lid])], []);
    }

    private static Curve Ramp(float from, float to, int frames = 12) => new(CurveShape.Linear, [CurveKey.Smooth(0, from), CurveKey.Smooth(frames, to)]);

    internal static MaterialClip Flash(string material = "Mt_Body", string name = "open") => new(name, 12, false,
        [new MaterialTrack(material, [new ParamTrack("const_color0", [new ParamCurve(4, Ramp(1, 30))]), new ParamTrack("tex_srt0", [new ParamCurve(16, Ramp(-2, 0.5f))])], [])]);

    private static JsonNode Json(byte[] glb) => JsonNode.Parse(Encoding.UTF8.GetString(glb, 20, BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(12))))!;

    private static AnimationImport ReadBack(ModelDocument document, params AnimationClip[] clips) =>
        GltfImporter.Read(GltfExporter.Write(document, 0, clips).Bytes, "back.glb", document, 0, (name, family) => clips.FirstOrDefault(c => c.Name == name && c.Kind.Family() == family));

    [Fact]
    public void BoneAnimationReadsBackAsItWasWritten()
    {
        ModelDocument document = Document();
        BoneTrack lid = new("lid", false, false, null, null, null, [new ChannelCurve(BoneChannel.RotationX, Ramp(0, 1.2f)), new ChannelCurve(BoneChannel.PositionZ, Ramp(0, 3))]);
        SkeletalClip open = new("open", 12, true, [lid]);
        SkeletalClip back = Assert.IsType<SkeletalClip>(Assert.Single(ReadBack(document, open).Clips).Clip);
        Assert.Equal(("open", 12, true), (back.Name, back.FrameCount, back.Loop));
        BoneData bone = document.Models[0].Skeleton[1];
        for (int frame = 0; frame <= 12; frame++)
        {
            BonePose wanted = SkeletonSampler.Pose(bone, lid, frame), read = SkeletonSampler.Pose(bone, back.Tracks.Single(t => t.Bone == "lid"), frame);
            Assert.True(Vector3.Distance(wanted.Position, read.Position) < 1e-3f, $"position at {frame}: {read.Position}");
            Assert.True(MathF.Abs(Quaternion.Dot(wanted.Rotation.Quaternion, read.Rotation.Quaternion)) > 0.999999f, $"rotation at {frame}");
        }
    }

    [Fact]
    public void ValuesBeyondASlidersEndsAreScaledToItAndReadBack()
    {
        ModelDocument document = Document();
        byte[] glb = GltfExporter.Write(document, 0, [Flash()]).Bytes;
        JsonNode carrier = Json(glb)["meshes"]!.AsArray().Single(m => (string?)m!["name"] == "Material Values")!;
        Assert.Equal(["Mt_Body|const_color0.Y [0..30]", "Mt_Body|tex_srt0.ShiftX [-2..1]"], carrier["extras"]!["targetNames"]!.AsArray().Select(n => (string)n!));
        Assert.All(carrier["weights"]!.AsArray(), w => Assert.InRange((float)w!, 0f, 1f));

        MaterialClip back = Assert.IsType<MaterialClip>(Assert.Single(ReadBack(document, Flash()).Clips).Clip);
        foreach (ParamTrack param in Flash().Tracks[0].Params)
        {
            ParamCurve read = Assert.Single(Assert.Single(back.Tracks).Params.Single(p => p.Param == param.Param).Curves);
            Assert.All(Enumerable.Range(0, 13), f => Assert.Equal(param.Curves[0].Curve.At(f), read.Curve.At(f), 0.02f));
        }
    }

    [Fact]
    public void ValuesAnotherAnimationDrivesOfAMaterialTheModelLacksArePassedOver()
    {
        MaterialClip other = new("shut", 12, false, [new MaterialTrack("Mt_Elsewhere_With_A_Name_Longer_Than_A_Shape_Key_Holds", [], [new PatternTrack("_a0", Curve.Constant(0))])]) { Textures = ["Other_Alb"] };
        AnimationImport import = ReadBack(Document(), Flash(), other);
        Assert.Empty(import.Notes);
        MaterialClip open = Assert.IsType<MaterialClip>(import.Clips.Single(c => c.Clip.Name == "open").Clip);
        Assert.Equal("Mt_Body", Assert.Single(open.Tracks).Material);
    }

    [Fact]
    public void AnAnimationThatOnlyCarriesAnotherFamilysValuesDoesNotReplaceIt()
    {
        MaterialClip colour = new("open", 12, false, [new MaterialTrack("Mt_Body", [new ParamTrack("const_color0", [new ParamCurve(0, Ramp(1, 0))])], [])]);
        VisibilityClip hidden = new("open", 0, false, [new BoneVisibilityTrack("lid", Curve.Constant(0))]);
        AnimationImport import = ReadBack(Document(), colour, hidden);
        Assert.Empty(import.Notes);
        VisibilityClip back = Assert.Single(import.Clips.Select(c => c.Clip).OfType<VisibilityClip>());
        Assert.Equal(0, back.FrameCount);
        Assert.False(Assert.Single(back.Tracks).Visible.IsOn(0));
        Assert.Equal(12, Assert.Single(import.Clips.Select(c => c.Clip).OfType<MaterialClip>()).FrameCount);
    }

    [Fact]
    public void AClipThatHoldsItsValuesWhereTheModelHasThemReadsBack()
    {
        VisibilityClip shown = new("open", 12, false, [new BoneVisibilityTrack("lid", Curve.Constant(1))]);
        AnimationImport import = ReadBack(Document(), shown);
        Assert.Empty(import.Notes);
        VisibilityClip back = Assert.IsType<VisibilityClip>(Assert.Single(import.Clips).Clip);
        Assert.Equal(12, back.FrameCount);
        Assert.True(Assert.Single(back.Tracks).Visible.IsOn(0));
    }

    [Fact]
    public void RestingValuesDoNotReplaceAClipThatMovesThem()
    {
        ModelDocument document = Document();
        VisibilityClip shown = new("open", 12, false, [new BoneVisibilityTrack("lid", Curve.Constant(1))]);
        VisibilityClip hidden = new("open", 12, false, [new BoneVisibilityTrack("lid", Curve.Constant(0))]);
        AnimationImport import = GltfImporter.Read(GltfExporter.Write(document, 0, [shown]).Bytes, "back.glb", document, 0, (_, family) => family == ClipKind.BoneVisibility ? hidden : null);
        Assert.Empty(import.Clips);
        Assert.Contains(import.Notes, n => n.Contains("left as it is for open"));
    }

    [Fact]
    public void ALongNameWithARangeFitsAndIsKnownAgain()
    {
        GltfParamValue value = new(new string('m', 60), "const_color0", false, 4, false);
        string name = GltfValueNames.Encode(value, new GltfRange(-12, 400));
        Assert.True(Encoding.UTF8.GetByteCount(name) <= 63, name);
        Assert.EndsWith(" [-12..400]", name);
        Assert.Equal((value, new GltfRange(-12, 400)), GltfValueNames.Decode(name, GltfValueNames.Index([value])));
    }
}
