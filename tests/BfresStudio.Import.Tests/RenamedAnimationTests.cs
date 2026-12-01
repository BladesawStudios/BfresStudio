using BfresSharp;
using BfresSharp.Model;
using BfresSharp.Model.Material;

namespace BfresStudio.Import.Tests;

public sealed class RenamedAnimationTests
{
    private static Curve Rising => new(CurveShape.Linear, [CurveKey.Smooth(0f, 0f), CurveKey.Smooth(10f, 1f)]);

    private static AnimationClip[] Clips(string material) =>
    [
        new SkeletalClip("Walk", 10, true, [new BoneTrack("root", false, false, null, null, null, [new ChannelCurve(BoneChannel.PositionX, Rising)])]),
        new MaterialClip("Glow", 10, true, [new MaterialTrack(material, [new ParamTrack("glow", [new ParamCurve(0, Rising)])], [])]),
        new VisibilityClip("Blink", 10, true, [new BoneVisibilityTrack("root", new Curve(CurveShape.Step, [CurveKey.Smooth(0f, 1f), CurveKey.Smooth(5f, 0f)]))]),
    ];

    // A file with an animation of each kind, of one model or of two that share their names.
    private static ModelDocument Animated(int models)
    {
        ResFile file = BfresFile.Read(BfresImporterTests.TexturedQuad());
        for (int i = 1; i < models; i++)
        {
            ResFile other = BfresFile.Read(BfresImporterTests.TexturedQuad());
            ResModel copy = other.Models.Values[0];
            copy.Name = $"Second{i}";
            file.Models.Add(copy.Name, copy);
        }

        ModelDocument plain = BfresImporter.Read(BfresFile.Write(file), "q.bfres");
        ModelDocument given = plain.Editor!.Apply(plain, new ImportAnimations(0, Clips("mat")));
        return BfresImporter.Read(given.Editor!.Write(), "q.bfres");
    }

    private static string[][] Targets(ModelDocument document) => [.. document.Animations!.OrderBy(c => c.Name, StringComparer.Ordinal).Select(c => c.Targets.ToArray())];

    [Fact]
    public void ARenamedBoneAndMaterialAreAnimatedUnderTheirNewNamesAndUndoRestoresTheFile()
    {
        ModelDocument document = Animated(1);
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        ModelDocument renamed = editor.Apply(editor.Apply(document, new RenameBone(0, 0, "hips")), new RenameMaterial(0, 0, "Mt_New"));
        string[][] expected = [["hips"], ["Mt_New"], ["hips"]];
        Assert.Equal(expected, Targets(renamed));
        byte[] after = editor.Write();
        Assert.Equal(expected, Targets(BfresImporter.Read(after, "q.bfres")));
        editor.Undo();
        Assert.Equal(document, editor.Undo());
        Assert.Equal(before, editor.Write());
        editor.Redo();
        editor.Redo();
        Assert.Equal(after, editor.Write());
    }

    [Fact]
    public void ANameAnotherModelKeepsStaysAnimatedBesideTheNewOne()
    {
        ModelDocument document = Animated(2);
        IModelEditor editor = document.Editor!;
        byte[] before = editor.Write();
        ModelDocument renamed = editor.Apply(editor.Apply(document, new RenameBone(0, 0, "hips")), new RenameMaterial(0, 0, "Mt_New"));
        string[][] expected = [["root", "hips"], ["mat", "Mt_New"], ["root", "hips"]];
        Assert.Equal(expected, Targets(renamed));
        byte[] after = editor.Write();
        ModelDocument reread = BfresImporter.Read(after, "q.bfres");
        Assert.Equal(expected, Targets(reread));
        // Both tracks of each clip hold the same curves.
        SkeletalClip walk = reread.Animations!.OfType<SkeletalClip>().Single();
        Assert.Equal(walk.Tracks[0].Channels[0].Curve.At(5f), walk.Tracks[1].Channels[0].Curve.At(5f));
        MaterialClip glow = reread.Animations!.OfType<MaterialClip>().Single();
        Assert.Equal(glow.Tracks[0].Params[0].Curves[0].Curve.At(5f), glow.Tracks[1].Params[0].Curves[0].Curve.At(5f));
        VisibilityClip blink = reread.Animations!.OfType<VisibilityClip>().Single();
        Assert.False(blink.Tracks[1].Visible.IsOn(7f));
        editor.Undo();
        editor.Undo();
        Assert.Equal(before, editor.Write());
    }
}
