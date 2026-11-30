using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class ImportMatchTests
{
    private static readonly Vector3[] Square = [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)];

    // A skinned square: the corners of its left edge follow the root, those of its right one the arm.
    private static ImportedModel Imported(Vector3[]? places = null, uint[]? indices = null, int[]? from = null, float arm = 1f, Vector3? facing = null, float size = 1f, ColorSet[]? colours = null)
    {
        places ??= Square;
        from ??= [0, 1, 2, 3];
        ImportedMesh mesh = new()
        {
            Name = "Square", MaterialIndex = 0, Positions = [.. from.Select(v => places[v])], Normals = [.. from.Select(v => v == 2 ? facing ?? Vector3.UnitZ : Vector3.UnitZ)],
            Uvs = [[.. from.Select(v => new Vector2(Square[v].X, Square[v].Y))]], Colors = colours ?? [], Influences = 2,
            BoneIndices = [.. from.SelectMany(_ => new[] { 0, 1 })], Weights = [.. from.SelectMany(v => v is 1 or 2 ? new[] { 1f - arm, arm } : [1f, 0f])],
            RigidBone = -1, Indices = indices ?? [0, 1, 2, 0, 2, 3],
        };
        ImportedBone root = ImportedBone.At("root", -1, Matrix4x4.Identity, Matrix4x4.Identity);
        ImportedBone limb = ImportedBone.At("arm", 0, Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(1, 0, 0), Matrix4x4.Identity);
        return new ImportedModel { Name = "m", Bones = [root, limb], Meshes = [mesh], Materials = [], Notes = [] };
    }

    private static ModelData Model()
    {
        ShapeData shape = new("Square", 0, [], [], [], [0, 1, 2, 0, 2, 3], Vector3.Zero, Vector3.One);
        // An object with nothing a file can hold.
        ShapeData empty = new("Empty", 0, [], [], [], [], Vector3.Zero, Vector3.Zero);
        return new ModelData("m", [shape, empty], [new MaterialData("Mt", "", "", [], [], 0, 0)],
            [new BoneData("root", -1, default, default, Vector3.One, default), new BoneData("arm", 0, Vector3.UnitX, default, Vector3.One, Vector3.UnitX)]);
    }

    private static bool Same(ImportedModel changed) => ImportMatch.Of(Model(), Imported(), changed).Kept.ContainsKey(0);

    [Fact]
    public void AMeshWhoseVerticesAndTrianglesComeInAnotherOrderIsTheSame()
    {
        // The triangles the other way round, each starting at another corner, and no vertex shared between them.
        Assert.True(Same(Imported(indices: [0, 1, 2, 3, 4, 5], from: [2, 3, 0, 1, 2, 0])));
    }

    [Fact]
    public void AMovedCornerOrAChangedWeightMakesAnotherMesh()
    {
        Assert.False(Same(Imported([new(0, 0, 0), new(1, 0, 0), new(1, 1.01f, 0), new(0, 1, 0)])));
        Assert.False(Same(Imported(arm: 0.5f)));
        Assert.False(Same(Imported(indices: [0, 2, 1, 0, 2, 3])));
    }

    [Fact]
    public void APaintedMeshIsAnotherOneAndAResavedColourIsNot()
    {
        static ColorSet[] Painted(float red, bool alpha = true) => [new([.. Enumerable.Repeat(new Vector4(red, 0.5f, 0.5f, alpha ? 0.5f : 1f), 4)], alpha)];
        bool Kept(ColorSet[] now) => ImportMatch.Of(Model(), Imported(colours: Painted(2f)), Imported(colours: now)).Kept.ContainsKey(0);
        Assert.True(Kept(Painted(1f, alpha: false)));
        // A file that has dropped the colours says nothing against the object's.
        Assert.True(Kept([]));
        Assert.False(Kept(Painted(0.7f)));
        Assert.False(Kept([.. Painted(2f), .. Painted(0.1f)]));
    }

    [Fact]
    public void ImportingAModelAsItIsChangesNothing()
    {
        ImportedModel file = Imported();
        ImportMatch match = ImportMatch.Of(Model(), Imported(), file);
        Assert.True(match.Skeleton);
        Assert.Equal([1], match.Unwritten);
        Assert.Empty(ModelImport.ToReplaceEdit(Model(), 0, file, [0], [0], match).Edits);
        Assert.Empty(ModelImport.ToReplaceObjectsEdit(Model(), 0, file, [0], [0], true, 0, match).Edits);
    }

    [Fact]
    public void OnlyAChangedMeshIsMadeAnewAndAnObjectTheFileCannotHoldGoesWithTheModel()
    {
        ImportedModel file = Imported(arm: 0.5f);
        Batch edit = ModelImport.ToReplaceObjectsEdit(Model(), 0, file, [0], [0], true, 0, ImportMatch.Of(Model(), Imported(), file));
        Assert.Equal([1, 0], edit.Edits.OfType<DeleteShape>().Select(d => d.Shape));
        NewShape made = Assert.Single(Assert.Single(edit.Edits.OfType<AddShapes>()).Shapes);
        Assert.Equal("Square", made.Name);
    }

    [Fact]
    public void AMeshThatDiffersOnlyInItsNormalsStaysUntilTheyAreAskedFor()
    {
        ImportedModel file = Imported(facing: Vector3.UnitX);
        ImportMatch match = ImportMatch.Of(Model(), Imported(), file);
        Assert.Equal([0], match.Relit);
        Assert.Empty(ModelImport.ToReplaceObjectsEdit(Model(), 0, file, [0], [0], true, 0, match).Edits);
        Batch taken = ModelImport.ToReplaceObjectsEdit(Model(), 0, file, [0], [0], true, 0, match.Without(new HashSet<int> { 0 }));
        Assert.Equal([0], taken.Edits.OfType<DeleteShape>().Select(d => d.Shape));
        Assert.Single(taken.Edits.OfType<AddShapes>());
    }

    [Fact]
    public void BonesSavedWithoutTheirScaleGetItBackAndTheirVerticesReturn()
    {
        ImportedModel original = Imported(size: 2f);
        // As Blender saves it: no scale on the arm, and what followed it drawn towards it by as much as the scale had spread it.
        Vector3[] drawn = [new(0, 0, 0), new(1, 0, 0), new(1, 0.5f, 0), new(0, 1, 0)];
        Assert.False(ImportMatch.Of(Model(), original, Imported(drawn)).Skeleton);
        ImportedModel back = RestScale.Restore(original, Imported(drawn));
        ImportMatch match = ImportMatch.Of(Model(), original, back);
        Assert.True(match.Skeleton);
        Assert.True(match.Kept.ContainsKey(0));
        Assert.Equal(1f, back.Meshes[0].Positions[2].Y, 4);
    }
}
