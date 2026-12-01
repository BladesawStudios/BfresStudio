namespace BfresStudio.Import.Tests;

public sealed class StateEditingTests
{
    private static ModelDocument Quad() => BfresImporter.Read(BfresImporterTests.TexturedQuad(), "q.bfres");

    [Fact]
    public void TheStateReadsHiddenMaterialsFromTheFileAndGuardsUnsavedChanges()
    {
        StudioState state = new();
        state.Open(Quad());
        Assert.Empty(state.Visibility.HiddenMaterials);
        state.Visibility.SetMaterialHidden(0, 0, true);
        Assert.True(state.Visibility.IsHidden(0, 0));
        Assert.True(state.Dirty);
        bool ran = false;
        state.Unsaved.Guard(() => ran = true);
        Assert.False(ran);
        state.Unsaved.Answer(UnsavedAnswer.Cancel);
        Assert.False(ran);
        state.Unsaved.Guard(() => ran = true);
        state.Unsaved.Answer(UnsavedAnswer.Discard);
        Assert.True(ran);
        Assert.True(state.Dirty);
        state.Undo();
        Assert.False(state.Visibility.IsHidden(0, 0));
    }

    [Fact]
    public void AFileWithoutChangesIsNotAskedAbout()
    {
        StudioState state = new();
        state.Open(Quad());
        int ran = 0;
        state.Unsaved.Guard(() => ran++);
        // Hiding in the view changes nothing in the file, a refused edit changes nothing, and an edit that is undone leaves nothing.
        state.Visibility.SetShapesHidden([new ShapeSelection(0, 0)], true);
        state.Edit(new RenameShape(0, 0, state.Document!.Models[0].Shapes[0].Name));
        state.Unsaved.Guard(() => ran++);
        state.Visibility.SetMaterialHidden(0, 0, true);
        state.Undo();
        state.Unsaved.Guard(() => ran++);
        Assert.Equal(3, ran);
        Assert.Null(state.Unsaved.Pending);
    }

    [Fact]
    public void NothingIsEditedWhileAnotherFileIsOpening()
    {
        StudioState state = new();
        state.Open(Quad());
        state.Visibility.SetMaterialHidden(0, 0, true);
        state.Opening = "next.bfres";
        state.Undo();
        state.Edit(new DeleteShape(0, 0));
        Assert.True(state.Visibility.IsHidden(0, 0));
        Assert.Single(state.Document!.Models[0].Shapes);
        Assert.Contains("next.bfres", state.Message);
        state.Opening = null;
        state.Undo();
        Assert.False(state.Visibility.IsHidden(0, 0));
    }

    [Fact]
    public void DeletingTheSelectedShapeClearsTheSelection()
    {
        StudioState state = new();
        state.Open(Quad());
        state.Selection.SelectShape(new ShapeSelection(0, 0));
        bool shapes = false;
        state.DocumentEdited += changed => shapes = changed;
        state.Edit(new DeleteShape(0, 0));
        Assert.True(shapes);
        Assert.Empty(state.Selection.Shapes);
        Assert.Null(state.Selection.Shape);
    }

    [Fact]
    public void SavingAnswerRunsTheWaitingActionOnlyAfterTheWrite()
    {
        StudioState state = new();
        state.Open(Quad());
        state.Visibility.SetMaterialHidden(0, 0, true);
        bool ran = false, asked = false;
        state.SaveRequested += () => asked = true;
        state.Unsaved.Guard(() => ran = true);
        state.Unsaved.Answer(UnsavedAnswer.Save);
        Assert.True(asked);
        Assert.False(ran);
        state.Unsaved.Saved(false);
        Assert.False(ran);
        state.Unsaved.Guard(() => ran = true);
        state.Unsaved.Answer(UnsavedAnswer.Save);
        state.Unsaved.Saved(true);
        Assert.True(ran);
        Assert.False(state.Dirty);
    }
}
