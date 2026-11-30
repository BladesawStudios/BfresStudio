using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class NamedPoseTests
{
    private static readonly NamedWrite Change = new("mat", "colour", 0, 1), Played = new("mat", "colour", 0, 2);

    [Fact]
    public void WithNoChangesThePoseIsAsItWas() => Assert.Null(NamedPose.Over(null, []));

    [Fact]
    public void ChangesAloneMakeAPoseThatMovesNothing()
    {
        NamedPose pose = NamedPose.Over(null, [Change])!;
        Assert.Equal([Change], pose.Values);
        Assert.Empty(pose.Bones);
        Assert.Empty(pose.HiddenShapes);
    }

    [Fact]
    public void WhatAPosePlaysComesAfterTheChangesSoThatItWins()
    {
        NamedPose playing = new(new Dictionary<string, Matrix4x4>(), [Played], [], new Dictionary<string, bool>(), new HashSet<string>());
        Assert.Equal([Change, Played], NamedPose.Over(playing, [Change])!.Values);
    }
}
