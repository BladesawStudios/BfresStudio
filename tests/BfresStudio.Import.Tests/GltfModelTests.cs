using System.Numerics;
using System.Text;

namespace BfresStudio.Import.Tests;

public sealed class GltfModelTests
{
    private static readonly string[] Names = ["Root", "Hips", "Spine", "Head"];

    // What pulls on each corner of the body: the first follows the last bone, and nothing follows the first.
    private static readonly string[] Pulled = ["Head=1.00", "Head=0.75 Hips=0.25", "Spine=1.00", "Hips=1.00"];

    // A skinned square and a square that rides the head, both of one material.
    private static ModelDocument Document()
    {
        float[] positions = [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0], normals = [0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1], uvs = [0, 0, 1, 0, 1, 0.25f, 0, 0.25f];
        uint[] indices = [0, 1, 2, 0, 2, 3];
        ShapeData body = new("Body", 0, positions, normals, uvs, indices, Vector3.Zero, Vector3.One, Skin: new SkinData(2, [3, 0, 3, 1, 2, 0, 1, 0], [1, 0, 0.75f, 0.25f, 1, 0, 1, 0]));
        ShapeData hat = new("Hat", 0, positions, normals, uvs, indices, Vector3.Zero, Vector3.One, Bone: 3);
        BoneData[] bones = [.. Names.Select((name, i) => new BoneData(name, i - 1, i == 0 ? Vector3.Zero : Vector3.UnitY, default, Vector3.One, new Vector3(0, i, 0)))];
        MaterialData material = new("Mt_Body", "", "", [], [], 0, 0, Params: [new("const_color0", new Vector4(1, 1, 1, 1)), new("tex_srt0", new Vector4(1, 1, 0, 0))], Turns: [new("tex_srt0", 0)], Modes: [new("tex_srt0", 0)]);
        return new ModelDocument("Doll.bfres", "", "", [new ModelData("m", [body, hat], [material], bones)], []);
    }

    // A document's model as it comes back from the GLB the studio writes of it.
    internal static ImportedModel RoundTrip(ModelDocument document, params AnimationClip[] clips) => GltfModelReader.Read(GltfExporter.Write(document, 0, clips).Bytes, "back.glb");

    private static ImportedModel ReadBack() => RoundTrip(Document(), GltfAnimationTests.Flash());

    private static string Pulls(IEnumerable<(string Bone, float Weight)> pulls) => string.Join(' ', pulls.Where(p => p.Weight > 0).OrderByDescending(p => p.Weight).Select(p => FormattableString.Invariant($"{p.Bone}={p.Weight:0.00}")));

    [Fact]
    public void AGlbTheStudioWroteReadsBackAsItsModel()
    {
        ModelData wanted = Document().Models[0];
        ImportedModel read = ReadBack();
        Assert.Equal(Names, read.Bones.Select(b => b.Name));
        Assert.Equal([-1, 0, 1, 2], read.Bones.Select(b => b.ParentIndex));
        Assert.All(Enumerable.Range(0, 4), i => Assert.True(Vector3.Distance(read.Bones[i].BindWorld.Translation, wanted.Skeleton[i].Head) < 1e-5f));
        // The object that carries the animation's values is not one of the model's.
        Assert.Equal(["Body", "Hat"], read.Meshes.Select(m => m.Name));
        Assert.Equal("Mt_Body", Assert.Single(read.Materials).Name);
        ImportedMesh body = read.Meshes[0], hat = read.Meshes[1];
        Assert.Equal(wanted.Shapes[0].Indices, body.Indices);
        Assert.Equal(wanted.Shapes[0].Positions, body.Positions.SelectMany(p => new[] { p.X, p.Y, p.Z }));
        Assert.Equal(wanted.Shapes[0].Uvs, body.Uvs[0].SelectMany(u => new[] { u.X, u.Y }));
        Assert.Equal(Pulled, Enumerable.Range(0, 4).Select(v => Pulls(Enumerable.Range(0, body.Influences).Select(k => (read.Bones[body.BoneIndices[v * body.Influences + k]].Name, body.Weights[v * body.Influences + k])))));
        Assert.Equal((0, 3), (hat.Influences, hat.RigidBone));
    }

    [Fact]
    public void AReplacedSkeletonsObjectsFollowTheSameBonesOnceSaved()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(Vector3.Zero), "m.bfres");
        IModelEditor editor = document.Editor!;
        editor.Apply(document, ModelImport.ToReplaceEdit(document.Models[0], 0, ReadBack(), [0, 1], [0, 0]));
        byte[] saved = editor.Write();
        ModelData back = BfresImporter.Read(saved, "m.bfres").Models[0];
        SkinData skin = back.Shapes.Single(s => s.Name == "Body").Skin!;
        Assert.Equal(Pulled, Enumerable.Range(0, 4).Select(v => Pulls(Enumerable.Range(0, skin.Influences).Select(k => (back.Skeleton[skin.Bones[v * skin.Influences + k]].Name, skin.Weights[v * skin.Influences + k])))));
        // The shape lists the bones its vertices follow.
        Assert.Equal<ushort>([1, 2, 3], BfresSharp.BfresFile.Read(saved).Models.Values[0].Shapes.Values.Single(s => s.Name == "Body").SkinBoneIndices);
    }

    [Fact]
    public void ATurnedFileIsTurnedAboutXThenYThenZ()
    {
        GltfExport export = GltfExporter.Write(Document(), 0, []);
        ImportedModel read = GltfModelReader.Read(export.Bytes, "back.glb", new ModelImportOptions(TurnDegrees: new Vector3(90, 90, 90)));
        // The corner at X is turned about X onto itself, about Y to -Z and about Z, which leaves it there.
        Assert.True(Vector3.Distance(read.Meshes[0].Positions[1], -Vector3.UnitZ) < 1e-5f);
        // The second bone, up Y, goes to Z, about Y to X and about Z back to Y.
        Assert.True(Vector3.Distance(read.Bones[1].BindWorld.Translation, Vector3.UnitY) < 1e-5f);
    }

    [Fact]
    public void AFileThatCannotBeReadSaysWhy()
    {
        byte[] compressed = Encoding.UTF8.GetBytes("""{"asset":{"version":"2.0"},"extensionsRequired":["KHR_draco_mesh_compression"]}""");
        Assert.Contains("compressed", Assert.Throws<InvalidDataException>(() => GltfModelReader.Read(compressed, "packed.gltf")).Message);
        Assert.Throws<InvalidDataException>(() => GltfModelReader.Read([1, 2, 3, 4], "broken.glb"));
    }
}
