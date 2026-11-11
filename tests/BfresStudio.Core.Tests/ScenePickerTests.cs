using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class ScenePickerTests
{
    private static readonly Vector2 Size = new(200, 200);

    // A square in the plane z = 0 spanning -1..1, and a camera on +Z looking at it.
    private static ModelDocument Document(params BoneData[] bones)
    {
        ShapeData shape = new("quad", 0, [-1, -1, 0, 1, -1, 0, 1, 1, 0, -1, 1, 0], [], [], [0, 1, 2, 0, 2, 3], new Vector3(-1, -1, 0), new Vector3(1, 1, 0));
        return new ModelDocument("x.bfres", "", "", [new ModelData("m", [shape], [], bones)], []);
    }

    private static Matrix4x4 Camera() => Matrix4x4.CreateLookAt(new Vector3(0, 0, 5), Vector3.Zero, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfView(0.7f, 1f, 0.1f, 100f);

    [Fact]
    public void ClickOnShapePicksIt()
    {
        Pick pick = ScenePicker.Pick(Document(), Camera(), Size, new Vector2(100, 100), true);
        Assert.Equal(new ShapeSelection(0, 0), pick.Shape);
        Assert.Null(pick.Bone);
    }

    [Fact]
    public void ClickOnNothingPicksNothing()
    {
        Pick pick = ScenePicker.Pick(Document(), Camera(), Size, new Vector2(2, 2), true);
        Assert.Null(pick.Shape);
        Assert.Null(pick.Bone);
    }

    [Fact]
    public void BoneInFrontOfTheShapeWins()
    {
        BoneData root = new("root", -1, default, default, Vector3.One, new Vector3(-0.5f, 0, 1)), child = new("child", 0, default, default, Vector3.One, new Vector3(0.5f, 0, 1));
        Pick pick = ScenePicker.Pick(Document(root, child), Camera(), Size, new Vector2(100, 100), true);
        // The root's bone reaches to its child, so the span between them is the root's.
        Assert.Equal(new BoneSelection(0, 0), pick.Bone);
        Assert.Null(pick.Shape);
    }

    [Fact]
    public void BoneBehindTheShapeLoses()
    {
        BoneData root = new("root", -1, default, default, Vector3.One, new Vector3(-0.5f, 0, -1)), child = new("child", 0, default, default, Vector3.One, new Vector3(0.5f, 0, -1));
        Pick pick = ScenePicker.Pick(Document(root, child), Camera(), Size, new Vector2(100, 100), true);
        Assert.Null(pick.Bone);
        Assert.Equal(new ShapeSelection(0, 0), pick.Shape);
    }

    [Fact]
    public void HiddenSkeletonIsNotPicked()
    {
        BoneData root = new("root", -1, default, default, Vector3.One, new Vector3(-0.5f, 0, 1)), child = new("child", 0, default, default, Vector3.One, new Vector3(0.5f, 0, 1));
        Assert.Null(ScenePicker.Pick(Document(root, child), Camera(), Size, new Vector2(100, 100), false).Bone);
    }
}
