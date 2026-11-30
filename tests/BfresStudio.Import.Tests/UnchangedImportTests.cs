using System.Numerics;
using BfresSharp;
using BfresSharp.Container;
using BfresSharp.Model;

namespace BfresStudio.Import.Tests;

// What is exported and imported back as it was leaves a file as it was.
public sealed class UnchangedImportTests
{
    private static SkeletalClip Walk()
    {
        Curve swing = new(CurveShape.Cubic, [CurveKey.Smooth(0, 0, 0.2f), CurveKey.Smooth(6, 1, 0), CurveKey.Smooth(12, 0, -0.2f)]);
        BoneTrack Track(string bone) => new(bone, false, false, Vector3.One, Vector4.Zero, Vector3.Zero, [new ChannelCurve(BoneChannel.RotationZ, swing)]);
        return new SkeletalClip("walk", 12, true, [Track("root"), Track("arm")]);
    }

    private static ModelDocument Document()
    {
        ShapeData shape = new("tip", 0, [0, 0, 0, 1, 0, 0, 0, 1, 0], [], [], [0, 1, 2], Vector3.Zero, Vector3.One, Skin: new SkinData(1, [1, 1, 1], [1f, 1f, 1f]));
        BoneData[] bones = [new("root", -1, default, default, Vector3.One, default), new("arm", 0, Vector3.UnitX, default, Vector3.One, Vector3.UnitX)];
        return new ModelDocument("m.bfres", "", "", [new ModelData("m", [shape], [], bones)], []);
    }

    private static AnimationImport ReadBack(AnimationClip written, AnimationClip game) =>
        GltfImporter.Read(GltfExporter.Write(Document(), 0, [written]).Bytes, "back.glb", Document(), 0, (_, _) => game);

    [Fact]
    public void AClipExportedAndReadBackIsTheGamesOwn()
    {
        SkeletalClip walk = Walk();
        ImportedClip back = Assert.Single(ReadBack(walk, walk).Clips);
        Assert.True(back.Unchanged);
        Assert.Same(walk, back.Clip);
    }

    [Fact]
    public void OnlyTheBoneThatMovesOtherwiseGetsANewTrack()
    {
        SkeletalClip game = Walk();
        BoneTrack arm = game.Tracks[1] with { Channels = [new ChannelCurve(BoneChannel.RotationZ, Curve.Constant(0.7f))] };
        ImportedClip back = Assert.Single(ReadBack(game with { Tracks = [game.Tracks[0], arm] }, game).Clips);
        Assert.False(back.Unchanged);
        SkeletalClip read = Assert.IsType<SkeletalClip>(back.Clip);
        Assert.Same(game.Tracks[0], read.Tracks.Single(t => t.Bone == "root"));
        Assert.NotSame(arm, read.Tracks.Single(t => t.Bone == "arm"));
    }

    [Theory]
    [InlineData(600f, true)]
    [InlineData(1f, false)]
    public void TheSameSmallShiftIsNoChangeOnlyFarFromTheMiddle(float reach, bool unchanged)
    {
        ModelData model = Document().Models[0];
        BoneData far = model.Skeleton[1] with { Position = new Vector3(reach, 0, 0), Head = new Vector3(reach, 0, 0) };
        ModelDocument document = Document() with { Models = [model with { Bones = [model.Skeleton[0], far] }] };
        SkeletalClip game = Walk();
        BoneTrack shifted = game.Tracks[1] with { Position = new Vector3(reach + 5e-4f, 0, 0) };
        game = game with { Tracks = [game.Tracks[0], game.Tracks[1] with { Position = far.Position }] };
        byte[] glb = GltfExporter.Write(document, 0, [game with { Tracks = [game.Tracks[0], shifted] }]).Bytes;
        Assert.Equal(unchanged, Assert.Single(GltfImporter.Read(glb, "back.glb", document, 0, (_, _) => game).Clips).Unchanged);
    }

    [Fact]
    public void PuttingAClipAsTheFileHasItLeavesTheStoredOneAlone()
    {
        ResFile file = new() { Platform = BfresPlatform.Switch };
        AnimationWriter.Put(file, Walk(), BoneScaling.Standard, null);
        var stored = Assert.Single(file.SkeletalAnims.Values);
        AnimationWriter.Put(file, Assert.Single(AnimationReader.Clips(file, null).OfType<SkeletalClip>()), BoneScaling.Standard, null);
        Assert.Same(stored, Assert.Single(file.SkeletalAnims.Values));
    }

    [Fact]
    public void AnObjectRidingOneBoneAVertexKeepsToItsRigidMatrices()
    {
        ResFile file = BfresFile.Read(BfresImporterTests.Triangle(new Vector3(0, 1, 0)));
        var skeleton = file.Models.Values[0].Skeleton;
        skeleton.Bones.Values[0].RigidMatrixIndex = 0;
        skeleton.MatrixToBoneList = [0];
        ModelDocument document = BfresImporter.Read(BfresFile.Write(file), "m.bfres");
        NewShape rides = new("Rides", 0, [0, 1, 0, 1, 1, 0, 0, 2, 0], [0, 0, 1, 0, 0, 1, 0, 0, 1], [], [0, 1, 2], new NewSkin(["root"], 1, [0, 0, 0], [1, 1, 1]));
        IModelEditor editor = document.Editor!;
        editor.Apply(document, new AddShapes(0, [rides], 0));
        byte[] saved = editor.Write();
        var model = BfresFile.Read(saved).Models.Values[0];
        var shape = model.Shapes.Values.Single(s => s.Name == "Rides");
        Assert.Equal(1, shape.VertexSkinCount);
        Assert.Equal<ushort>([0], shape.SkinBoneIndices);
        var buffer = model.VertexBuffers[shape.VertexBufferIndex];
        Assert.False(buffer.Attributes.ContainsKey("_w0"));
        // The vertices are stored in the bone's space and stand where they were in the model's.
        Assert.Equal(rides.Positions, BfresImporter.Read(saved, "m.bfres").Models[0].Shapes[^1].Positions);
        Assert.Equal(0f, BitConverter.ToSingle(buffer.Streams[buffer.Attributes["_p0"].BufferIndex].Data.ToArray(), 4), 5);
    }

    // Models of the game go out as glTF and come back over themselves; the file written is the file as it was. Needs BFRESSTUDIO_ROMFS.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AGameModelImportedAsItIsLeavesItsFileAsItWas(bool skeleton)
    {
        string? romfs = Environment.GetEnvironmentVariable("BFRESSTUDIO_ROMFS");
        if (romfs is null || !Directory.Exists(Path.Combine(romfs, "Model"))) return;
        int done = 0;
        List<string> changed = [];
        foreach (string path in Directory.GetFiles(Path.Combine(romfs, "Model"), "*.bfres.mc").Where(f => !f.Contains(".anim.")).Take(40))
        {
            ModelDocument document;
            try { document = BfresImporter.Load(path, [romfs]); }
            catch (InvalidDataException) { continue; }
            if (document.Models.Count == 0 || document.Models[0].Shapes.Count == 0) continue;
            ModelData model = document.Models[0];
            byte[] before = document.Editor!.Write();
            ImportedModel imported = ModelSources.Exported(document, 0);
            ImportedModel file = GltfModelTests.RoundTrip(document);
            ImportMatch match = ImportMatch.Of(model, imported, file);
            int[] meshes = [.. Enumerable.Range(0, file.Meshes.Count)], materials = ModelImport.GuessMaterials(model, file);
            Batch edit = skeleton ? ModelImport.ToReplaceEdit(model, 0, file, meshes, materials, match)
                : ModelImport.ToReplaceObjectsEdit(model, 0, file, meshes, materials, file.Bones.Count > 0, 0, match);
            if (edit.Edits.Count > 0) document.Editor.Apply(document, edit);
            if (!document.Editor.Write().AsSpan().SequenceEqual(before)) changed.Add(Path.GetFileName(path));
            done++;
        }

        Assert.True(done > 0);
        Assert.Empty(changed);
    }
}
