using System.Numerics;
using BfresSharp;
using BfresSharp.Model;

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

    // A triangle skinned to the last of three bones, the middle one of which nothing is bound to.
    private static ModelDocument SkinnedPastAFreeBone()
    {
        ModelDocument document = BfresImporter.Read(BfresImporterTests.Triangle(default), "s.bfres");
        ShapeData shape = document.Models[0].Shapes[0];
        NewBone Bone(string name, int parent) => new(name, parent, Vector3.One, Quaternion.Identity, Vector3.Zero, Matrix4x4.Identity);
        NewShape skinned = new("Skinned", 0, shape.Positions, shape.Normals, shape.Uvs, shape.Indices, new NewSkin(["used"], 1, [0, 0, 0], [1, 1, 1]));
        document.Editor!.Apply(document, new Batch("Skin", [new DeleteShape(0, 0), new ReplaceSkeleton(0, [Bone("root", -1), Bone("free", 0), Bone("used", 0)]), new AddShapes(0, [skinned], 0)]));
        ResFile file = BfresFile.Read(document.Editor.Write());
        file.Models.Values[0].Skeleton.Bones.Values[1].SmoothMatrixIndex = -1;
        return BfresImporter.Read(BfresFile.Write(file), "s.bfres");
    }

    // The bones that pull on a vertex of the first object, leaving out its unused slots.
    private static int[] Pulling(ModelDocument document)
    {
        SkinData skin = document.Models[0].Shapes[0].Skin!;
        return [.. skin.Bones.Where((_, slot) => skin.Weights[slot] > 0)];
    }

    [Fact]
    public void DeletingABoneMovesTheSkinWithTheBonesAfterItAndHasTheGeometrySentAgain()
    {
        StudioState state = new();
        state.Open(SkinnedPastAFreeBone());
        Assert.Equal([2, 2, 2], Pulling(state.Document!));
        bool geometry = false;
        state.DocumentEdited += changed => geometry = changed;
        state.Edit(new DeleteBone(0, 1));
        Assert.True(geometry);
        Assert.Equal([1, 1, 1], Pulling(state.Document!));
        Assert.Equal([1, 1, 1], Pulling(BfresImporter.Read(state.Document!.Editor!.Write(), "s.bfres")));
        geometry = false;
        state.Undo();
        Assert.True(geometry);
        Assert.Equal([2, 2, 2], Pulling(state.Document!));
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
