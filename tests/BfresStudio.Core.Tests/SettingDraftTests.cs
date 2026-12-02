namespace BfresStudio.Core.Tests;

public sealed class SettingDraftTests
{
    private static readonly MaterialSetting Rough = new("rough", MaterialSettingKind.Float, [0.5], []);
    private static readonly MaterialSetting Metal = Rough with { Name = "metal" };
    private static readonly MaterialSetting Priority = new("priority", MaterialSettingKind.Int, [0], []);
    private static readonly MaterialSelection At = new(0, 0);

    private readonly Recorder _shaded = new();
    private readonly Editor _editor = new();
    private readonly StudioState _state = new();

    public SettingDraftTests()
    {
        _state.Shaded = _shaded;
        _state.Open(Document(_editor));
    }

    private static ModelDocument Document(IModelEditor editor, string path = "m.bfres")
    {
        MaterialData material = new("mat", "a", "s", [], [], 1, 0, Parameters: [Rough, Metal], RenderInfos: [Priority]);
        return new ModelDocument(path, "Switch", "10", [new ModelData("m", [], [material])], [], [], editor, []);
    }

    private static MaterialSetting At2(double number) => Rough with { Numbers = [number] };

    private static double Number(ModelDocument document) => document.Models[0].Materials[0].Parameters![0].Numbers[0];

    [Fact]
    public void AHeldValueIsShownAndIsNotYetAnEdit()
    {
        ModelDocument opened = _state.Document!;
        _state.Draft.Hold(At, false, At2(2));
        Assert.Equal(2, Number(_shaded.Shown!));
        Assert.Equal(0.5, Number(opened));
        Assert.Same(opened, _state.Document);
        Assert.Equal([2.0], _state.Draft.Shown(At, false, Rough).Numbers);
        Assert.Empty(_editor.Edits);
    }

    [Fact]
    public void ItBecomesOneEditOnceNoControlIsInUse()
    {
        _state.Draft.Hold(At, false, At2(2));
        _state.Draft.Settle(true);
        _state.Draft.Hold(At, false, At2(3));
        _state.Draft.Settle(true);
        Assert.Empty(_editor.Edits);
        _state.Draft.Settle(false);
        _state.Draft.Settle(false);
        SetMaterialSetting edit = Assert.IsType<SetMaterialSetting>(Assert.Single(_editor.Edits));
        Assert.Equal([3.0], edit.Setting.Numbers);
        Assert.False(edit.RenderInfo);
        Assert.Null(_shaded.Shown);
    }

    [Fact]
    public void TheValueTheMaterialHasIsNoEdit()
    {
        _state.Draft.Hold(At, false, At2(2));
        _state.Draft.Hold(At, false, At2(0.5));
        _state.Draft.Settle(false);
        Assert.Empty(_editor.Edits);
        Assert.Null(_shaded.Shown);
    }

    [Fact]
    public void AnotherSettingShowsItsOwnValue()
    {
        _state.Draft.Hold(At, false, At2(2));
        Assert.Same(Metal, _state.Draft.Shown(At, false, Metal));
        Assert.Same(Rough, _state.Draft.Shown(new MaterialSelection(0, 1), false, Rough));
        Assert.Same(Rough, _state.Draft.Shown(At, true, Rough));
    }

    [Fact]
    public void TakingUpAnotherSettingMakesTheHeldValueAnEditFirst()
    {
        _state.Draft.Hold(At, false, At2(2));
        _state.Draft.Settle(true);
        _state.Draft.Hold(At, false, Metal with { Numbers = [3] });
        Assert.Equal("rough", Assert.IsType<SetMaterialSetting>(Assert.Single(_editor.Edits)).Setting.Name);
        _state.Draft.Settle(false);
        Assert.Equal(["rough", "metal"], _editor.Edits.Cast<SetMaterialSetting>().Select(e => e.Setting.Name));
    }

    [Fact]
    public void RenderInfoIsHeldTheSameWayWithNothingShownAhead()
    {
        _state.Draft.Hold(At, true, Priority with { Numbers = [2] });
        Assert.Null(_shaded.Shown);
        Assert.Equal([2.0], _state.Draft.Shown(At, true, Priority).Numbers);
        _state.Draft.Settle(false);
        Assert.True(Assert.IsType<SetMaterialSetting>(Assert.Single(_editor.Edits)).RenderInfo);
    }

    [Fact]
    public void WhatWasHeldAgainstAnotherDocumentIsDropped()
    {
        _state.Draft.Hold(At, false, At2(2));
        _state.Open(Document(_editor, "other.bfres"));
        Assert.Same(Rough, _state.Draft.Shown(At, false, Rough));
        _state.Draft.Settle(false);
        Assert.Empty(_editor.Edits);
    }

    private sealed class Editor : IModelEditor
    {
        public List<ModelEdit> Edits { get; } = [];

        public ModelDocument Apply(ModelDocument current, ModelEdit edit)
        {
            Edits.Add(edit);
            return current with { };
        }

        public string? UndoLabel => null;

        public string? RedoLabel => null;

        public ModelDocument Undo() => throw new InvalidOperationException();

        public ModelDocument Redo() => throw new InvalidOperationException();

        public bool Dirty => Edits.Count > 0;

        public IReadOnlySet<int> RemovedShapes(int model) => new HashSet<int>();

        public int OriginalMaterial(int model, int index) => index;

        public byte[] Write() => [];

        public void MarkSaved() { }
    }

    private sealed class Recorder : IShadedProvider
    {
        public ModelDocument? Shown { get; private set; }

        public void Preview(ModelDocument? shown) => Shown = shown;

        public void DocumentChanged(ModelDocument? document) => Shown = null;

        public void DocumentEdited(ModelDocument document) => Shown = null;

        public string Status => "";

        public ShadedOptions Options => ShadedOptions.None;

        public bool Busy => false;

        public string Activity => "";

        public float Progress => -1f;

        public ShadedFailure? TakeFailure() => null;

        public void ReleaseCache() { }

        public ShadedFrame? Render(OrbitCamera camera, int width, int height) => null;

        public void SetHiddenMaterials(IReadOnlyCollection<MaterialSelection> materials) { }

        public void Pose(PosedFrame? frame) { }

        public ShadedFrame? MaterialPreview(int model, int material, PreviewShape shape) => null;

        public ShadedFrame? CataloguePreview(CataloguePreviewRequest request) => null;

        public string CatalogueNote => "";
    }
}
