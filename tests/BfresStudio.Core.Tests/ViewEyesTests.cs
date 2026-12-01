using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class ViewEyesTests
{
    private static ShapeData Shape(string name) => new(name, 0, [], [], [], [], default, default);

    private static BoneData Bone(string name, int parent) => new(name, parent, Vector3.Zero, default, Vector3.One, Vector3.Zero);

    private static (StudioState State, ViewEyes Eyes, ModelDocument Document) Opened()
    {
        ModelData model = new("m", [Shape("a"), Shape("b")], [new MaterialData("one", "a", "s", [], [], 0, 0)], [Bone("root", -1), Bone("leaf", 0)]);
        StudioState state = new();
        state.Open(new ModelDocument("m.bfres", "Switch", "10", [model], []));
        state.Viewport.ShowSkeleton = true;
        return (state, new ViewEyes(state), state.Document!);
    }

    [Theory]
    [InlineData(new bool[0], 1)]
    [InlineData(new[] { true, true }, 1)]
    [InlineData(new[] { false, false }, 0)]
    [InlineData(new[] { true, false }, 2)]
    public void AnEyeSaysWhetherAllNoneOrSomeIsDrawn(bool[] shown, int eye) => Assert.Equal(eye, ViewEyes.Combine(shown));

    [Fact]
    public void HidingAModelClosesItsEyes()
    {
        var (_, eyes, document) = Opened();
        Assert.Equal(1, eyes.Models(document, [0]));
        eyes.SetModels(document, [0], true);
        Assert.Equal(0, eyes.Shapes(0, [0, 1]));
        Assert.Equal(0, eyes.Models(document, [0]));
    }

    [Fact]
    public void ABonesEyeFollowsItsBranch()
    {
        var (_, eyes, document) = Opened();
        IReadOnlyList<BoneData> bones = document.Models[0].Skeleton;
        eyes.SetBones([new BoneSelection(0, 1)], true);
        Assert.Equal(2, eyes.Branch(0, bones, 0));
        Assert.Equal(0, eyes.Branch(0, bones, 1));
    }

    [Fact]
    public void ShowingBonesTurnsTheSkeletonOn()
    {
        var (state, eyes, _) = Opened();
        state.Viewport.ShowSkeleton = false;
        Assert.Equal(0, eyes.Bones(0, [0, 1]));
        eyes.SetBones([new BoneSelection(0, 0)], false);
        Assert.True(state.Viewport.ShowSkeleton);
        Assert.Equal(1, eyes.Bones(0, [0, 1]));
    }
}
