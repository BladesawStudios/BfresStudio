using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class FileTabTests
{
    private readonly StudioState _state = new();

    private static ModelDocument Document(string path, IModelEditor? editor = null)
    {
        ShapeData shape = new("s", 0, [0, 0, 0, 1, 1, 1, 0, 1, 0], new float[9], new float[6], [0, 1, 2], Vector3.Zero, Vector3.One);
        return new ModelDocument(path, "Switch", "5.0.3", [new ModelData("m", [shape, shape], [new MaterialData("m0", "", "", [], [], 0, 0)])], [], [], editor, []);
    }

    [Fact]
    public void EachFileOpensInATabAndTheLastOpenedIsInFront()
    {
        _state.Open(Document("C:/a.bfres"));
        _state.Open(Document("C:/b.bfres"));
        Assert.Equal(["a.bfres", "b.bfres"], _state.Tabs.All.Select(t => t.Name));
        Assert.Equal(1, _state.Tabs.Active);
        Assert.Equal("C:/b.bfres", _state.Document!.Path);
    }

    [Fact]
    public void OpeningAFileThatIsOpenBringsItsTabForward()
    {
        _state.Open(Document("C:/a.bfres"));
        _state.Open(Document("C:/b.bfres"));
        ModelDocument first = _state.Tabs.All[0].Document;
        _state.Open(Document("C:/A.bfres"));
        Assert.Equal(2, _state.Tabs.All.Count);
        Assert.Equal(0, _state.Tabs.Active);
        Assert.Same(first, _state.Document);
    }

    [Fact]
    public void EachTabKeepsItsOwnSelectionHiddenShapesCameraAndInspectorChoices()
    {
        _state.Open(Document("C:/a.bfres"));
        _state.Selection.SelectShape(new ShapeSelection(0, 1));
        _state.Visibility.SetShapesHidden([new ShapeSelection(0, 0)], true);
        _state.Camera.Distance = 33f;
        _state.Tab = InspectorTab.Textures;
        _state.SelectedTexture = 2;
        _state.Open(Document("C:/b.bfres"));
        Assert.Null(_state.Selection.Shape);
        Assert.Empty(_state.Visibility.ViewHiddenShapes);
        Assert.NotEqual(33f, _state.Camera.Distance);
        Assert.Equal(-1, _state.SelectedTexture);

        _state.Selection.SelectShape(new ShapeSelection(0, 0));
        _state.Show(_state.Tabs.All[0]);
        Assert.Equal(new ShapeSelection(0, 1), _state.Selection.Shape);
        Assert.Equal([new ShapeSelection(0, 0)], _state.Visibility.ViewHiddenShapes);
        Assert.Equal(33f, _state.Camera.Distance);
        Assert.Equal((InspectorTab.Textures, 2), (_state.Tab, _state.SelectedTexture));

        _state.Show(_state.Tabs.All[1]);
        Assert.Equal(new ShapeSelection(0, 0), _state.Selection.Shape);
    }

    [Fact]
    public void AnEditChangesOnlyTheTabInFront()
    {
        _state.Open(Document("C:/a.bfres", new Editor()));
        ModelDocument untouched = _state.Document!;
        _state.Open(Document("C:/b.bfres", new Editor()));
        _state.Edit(new RenameMaterial(0, 0, "x"));
        Assert.True(_state.Tabs.All[1].Dirty);
        Assert.False(_state.Tabs.All[0].Dirty);
        Assert.Same(untouched, _state.Tabs.All[0].Document);
        Assert.Same(_state.Document, _state.Tabs.All[1].Document);
        _state.Show(_state.Tabs.All[0]);
        Assert.False(_state.Dirty);
        Assert.True(_state.Tabs.AnyDirty);
    }

    [Fact]
    public void ClosingTheTabInFrontBringsTheNextForward()
    {
        _state.Open(Document("C:/a.bfres"));
        _state.Open(Document("C:/b.bfres"));
        _state.Open(Document("C:/c.bfres"));
        _state.Show(_state.Tabs.All[1]);
        _state.CloseTab(_state.Tabs.All[1]);
        Assert.Equal(["a.bfres", "c.bfres"], _state.Tabs.All.Select(t => t.Name));
        Assert.Equal("C:/c.bfres", _state.Document!.Path);
        _state.CloseTab(_state.Tabs.All[1]);
        Assert.Equal("C:/a.bfres", _state.Document!.Path);
    }

    [Fact]
    public void ClosingATabBehindTheFrontOneLeavesTheFrontOneInFront()
    {
        _state.Open(Document("C:/a.bfres"));
        _state.Open(Document("C:/b.bfres"));
        _state.CloseTab(_state.Tabs.All[0]);
        Assert.Equal("C:/b.bfres", _state.Document!.Path);
        Assert.Equal(0, _state.Tabs.Active);
    }

    [Fact]
    public void ClosingTheLastTabLeavesTheStudioEmpty()
    {
        _state.Open(Document("C:/a.bfres"));
        int changed = 0;
        _state.DocumentChanged += () => changed++;
        _state.CloseTab(_state.Tabs.All[0]);
        Assert.Null(_state.Document);
        Assert.Empty(_state.Tabs.All);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void ShowingATabTellsTheAppTheDocumentChanged()
    {
        _state.Open(Document("C:/a.bfres"));
        _state.Open(Document("C:/b.bfres"));
        ModelDocument? seen = null;
        _state.DocumentChanged += () => seen = _state.Document;
        _state.ShowNext(1);
        Assert.Equal("C:/a.bfres", seen!.Path);
        _state.ShowNext(-1);
        Assert.Equal("C:/b.bfres", seen.Path);
    }

    [Fact]
    public void ClosingAskedAboutChangesWaitsForTheAnswer()
    {
        _state.Open(Document("C:/a.bfres", new Editor()));
        _state.Open(Document("C:/b.bfres", new Editor()));
        _state.Show(_state.Tabs.All[0]);
        _state.Edit(new RenameMaterial(0, 0, "x"));
        _state.RequestCloseTab(_state.Tabs.All[0]);
        Assert.NotNull(_state.Unsaved.Pending);
        Assert.Equal(2, _state.Tabs.All.Count);
        _state.Unsaved.Answer(UnsavedAnswer.Discard);
        Assert.Single(_state.Tabs.All);
    }

    [Fact]
    public void QuittingAsksAboutEveryTabWithChanges()
    {
        _state.Open(Document("C:/a.bfres", new Editor()));
        _state.Edit(new RenameMaterial(0, 0, "x"));
        _state.Open(Document("C:/b.bfres", new Editor()));
        _state.Open(Document("C:/c.bfres", new Editor()));
        _state.Edit(new RenameMaterial(0, 0, "x"));
        bool left = false;
        _state.Unsaved.GuardAll(() => left = true);
        Assert.Equal("C:/a.bfres", _state.Document!.Path);
        _state.Unsaved.Answer(UnsavedAnswer.Discard);
        Assert.False(left);
        Assert.Equal("C:/c.bfres", _state.Document!.Path);
        _state.Unsaved.Answer(UnsavedAnswer.Discard);
        Assert.True(left);
    }

    [Fact]
    public void CancellingTheQuestionKeepsEveryTabOpen()
    {
        _state.Open(Document("C:/a.bfres", new Editor()));
        _state.Edit(new RenameMaterial(0, 0, "x"));
        bool left = false;
        _state.Unsaved.GuardAll(() => left = true);
        _state.Unsaved.Answer(UnsavedAnswer.Cancel);
        Assert.False(left);
        Assert.True(_state.Dirty);
    }

    [Fact]
    public void QuittingWithNothingUnsavedDoesNotAsk()
    {
        _state.Open(Document("C:/a.bfres", new Editor()));
        bool left = false;
        _state.Unsaved.GuardAll(() => left = true);
        Assert.True(left);
        Assert.Null(_state.Unsaved.Pending);
    }

    [Fact]
    public void TheHistoryListsEveryStepAndAJumpGoesThere()
    {
        _state.Open(Document("C:/a.bfres", new Editor()));
        _state.Edit(new RenameMaterial(0, 0, "x"));
        _state.Edit(new RenameShape(0, 0, "x"));
        _state.Edit(new RenameBone(0, 0, "x"));
        Assert.Equal(["Rename Bone", "Rename Object", "Rename Material"], _state.UndoSteps);
        _state.Jump(2);
        Assert.Equal(["Rename Material"], _state.UndoSteps);
        Assert.Equal(["Rename Object", "Rename Bone"], _state.RedoSteps);
        _state.Jump(-2);
        Assert.Equal(["Rename Bone", "Rename Object", "Rename Material"], _state.UndoSteps);
        Assert.Empty(_state.RedoSteps);
    }

    // Keeps the labels of what was done, which is all the tabs and the history care about.
    private sealed class Editor : IModelEditor
    {
        private readonly List<(string Label, ModelDocument Before, ModelDocument After)> _undo = [], _redo = [];
        private (string, ModelDocument, ModelDocument)? _saved;

        public ModelDocument Apply(ModelDocument current, ModelEdit edit)
        {
            ModelDocument after = current with { };
            _undo.Add((edit.Label, current, after));
            _redo.Clear();
            return after;
        }

        public string? UndoLabel => _undo.Count == 0 ? null : _undo[^1].Label;

        public string? RedoLabel => _redo.Count == 0 ? null : _redo[^1].Label;

        public IReadOnlyList<string> UndoLabels => [.. _undo.AsEnumerable().Reverse().Select(s => s.Label)];

        public IReadOnlyList<string> RedoLabels => [.. _redo.AsEnumerable().Reverse().Select(s => s.Label)];

        public ModelDocument Undo()
        {
            var step = _undo[^1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Add(step);
            return step.Before;
        }

        public ModelDocument Redo()
        {
            var step = _redo[^1];
            _redo.RemoveAt(_redo.Count - 1);
            _undo.Add(step);
            return step.After;
        }

        public bool Dirty => _undo.Count > 0 && !Equals(_undo[^1], _saved);

        public IReadOnlySet<int> RemovedShapes(int model) => new HashSet<int>();

        public int OriginalMaterial(int model, int index) => index;

        public byte[] Write() => [];

        public void MarkSaved() => _saved = _undo.Count == 0 ? null : _undo[^1];
    }
}
