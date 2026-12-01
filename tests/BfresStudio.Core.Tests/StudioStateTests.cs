using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class StudioStateTests
{
    private static ShapeData Shape(string name, int material, Vector3 min, Vector3 max) =>
        new(name, material, [min.X, min.Y, min.Z, max.X, max.Y, max.Z, min.X, max.Y, min.Z], new float[9], new float[6], [0, 1, 2], min, max);

    private static ModelDocument Document() => new(
        "C:/models/test.bfres", "Switch", "5.0.3",
        [new ModelData("m", [Shape("a", 1, new Vector3(-1, 0, -1), new Vector3(1, 2, 1)), Shape("b", 0, new Vector3(3, 0, 0), new Vector3(5, 1, 1))], [new MaterialData("m0", "", "", [], [], 0, 0), new MaterialData("m1", "", "", [], [new MaterialTexture("_a0", "tex")], 0, 0)])],
        [new TextureInfo("tex", "BC1_UNORM", 64, 64, 1, 1, 7)]);

    [Fact]
    public void TheDocumentBoundsCoverEveryShape()
    {
        var (min, max) = Document().Bounds;
        Assert.Equal(new Vector3(-1, 0, -1), min);
        Assert.Equal(new Vector3(5, 2, 1), max);
    }

    [Fact]
    public void ADocumentWithoutGeometryHasADegenerateBoundsAtTheOrigin()
    {
        ModelDocument empty = new("x.bfres", "Switch", "1", [], []);
        Assert.Equal((Vector3.Zero, Vector3.Zero), empty.Bounds);
    }

    [Fact]
    public void TheDocumentCountsItsContents()
    {
        ModelDocument document = Document();
        Assert.Equal("test.bfres", document.Name);
        Assert.Equal(2, document.ShapeCount);
        Assert.Equal(2, document.MaterialCount);
        Assert.Equal(2, document.TriangleCount);
    }

    [Fact]
    public void OpeningFramesTheModelClearsTheSelectionAndTellsTheApp()
    {
        StudioState state = new();
        int changed = 0;
        state.DocumentChanged += () => changed++;
        state.Message = "old";
        state.Open(Document());
        Assert.Equal(1, changed);
        Assert.Null(state.Message);
        Assert.Null(state.Selection.Shape);
        Assert.Equal(new Vector3(2, 1, 0), state.Camera.Target);
        Assert.True(state.Camera.Distance > 3f);
    }

    [Fact]
    public void TheSelectedModelIsTheOneTheSelectionIsIn()
    {
        StudioState state = new();
        ModelDocument one = Document();
        state.Open(one with { Models = [one.Models[0], one.Models[0] with { Name = "n" }] });
        Assert.Equal(0, state.Selection.Model);
        state.Selection.SelectShape(new ShapeSelection(1, 0));
        Assert.Equal(1, state.Selection.Model);
        state.Selection.SelectMaterial(new MaterialSelection(0, 0));
        Assert.Equal(0, state.Selection.Model);
        state.Selection.SelectBone(new BoneSelection(1, 0));
        Assert.Equal(1, state.Selection.Model);
    }

    [Fact]
    public void SelectingAShapeSelectsItsMaterial()
    {
        StudioState state = new();
        state.Open(Document());
        state.Selection.SelectShape(new ShapeSelection(0, 0));
        Assert.Equal(new MaterialSelection(0, 1), state.Selection.Material);
        state.Selection.SelectShape(null);
        Assert.Null(state.Selection.Shape);
        Assert.Equal(new MaterialSelection(0, 1), state.Selection.Material);
    }

    [Fact]
    public void ShowTextureSwitchesTabsOnlyForATextureTheFileHas()
    {
        StudioState state = new();
        state.Open(Document());
        Assert.False(state.ShowTexture("missing"));
        Assert.Equal(InspectorTab.General, state.Tab);
        Assert.True(state.ShowTexture("tex"));
        Assert.Equal(InspectorTab.Textures, state.Tab);
        Assert.Equal(0, state.SelectedTexture);
    }

    [Fact]
    public void RequestOpenRaisesTheEvent()
    {
        StudioState state = new();
        bool asked = false;
        state.OpenRequested += () => asked = true;
        state.RequestOpen();
        Assert.True(asked);
    }

    [Fact]
    public void FlyingMovesTheEye()
    {
        OrbitCamera camera = new();
        Vector3 eye = camera.Eye;
        camera.Fly(new Vector3(0, 0, 2));
        Assert.True(Vector3.Distance(eye, camera.Eye) > 1.9f);
    }
}
