using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class MeshChannelsTests
{
    private static readonly Vector3[] Places = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)];

    // Colours another tool cannot hold as they are: brighter than white, below black, and with an alpha.
    private static ShapeData Stored(params string[] attributes)
    {
        float[] colours = [2.5f, 0.2f, -0.5f, 0.25f, 0.5f, 0.5f, 0.5f, 0.75f, 1, 0, 0, 0];
        return new ShapeData("s", 0, [.. Places.SelectMany(p => new[] { p.X, p.Y, p.Z })], [], [0, 0, 1, 0, 0, 1], [0, 1, 2], default, default, attributes,
            Channels: [new("_c0", colours), new("bake", [0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f])]);
    }

    private static ImportedMesh Mesh(Vector3[]? places = null, ColorSet[]? colours = null, params Vector2[][] further) => new()
    {
        Name = "s", MaterialIndex = 0, Positions = places ?? Places, Normals = [], Uvs = [[new(0, 0), new(1, 0), new(0, 1)], .. further], Colors = colours ?? [],
        Influences = 0, BoneIndices = [], Weights = [], RigidBone = -1, Indices = [0, 1, 2],
    };

    // As Blender gives back the first colour set: held to 0..1, rounded and without alpha.
    private static ColorSet Resaved() => new([new(1, 0.2005f, 0, 1), new(0.503f, 0.503f, 0.503f, 1), new(1, 0, 0, 1)], false);

    private static float[] Of(IReadOnlyList<VertexChannel> channels, string name) => channels.Single(c => c.Name == name).Values;

    [Fact]
    public void ColoursAnotherToolHasKeptAsItCanComeBackAsTheyWereStored()
    {
        IReadOnlyList<VertexChannel> made = MeshChannels.Of(Mesh(colours: [Resaved()]), Stored(), Stored());
        Assert.Equal(Of(Stored().Channels!, "_c0"), Of(made, "_c0"));
    }

    [Fact]
    public void AColourStoredAsReadIsNotTakenForABrighterOneAtTheSamePlace()
    {
        // Two vertices at one place: the first brighter than white, the second white.
        ShapeData was = new("s", 0, [0, 0, 0, 0, 0, 0, 1, 0, 0], [], [0, 0, 0, 0, 1, 0], [0, 1, 2], default, default, Channels: [new("_c0", [3, 3, 3, 1, 1, 1, 1, 1, 0, 0, 0, 1])]);
        ImportedMesh mesh = Mesh([new(0, 0, 0), new(0, 0, 0), new(1, 0, 0)], [new([Vector4.One, new(3, 3, 3, 1), new(0, 0, 0, 1)], true)]);
        Assert.Equal([1f, 1f, 1f, 1f, 3f, 3f, 3f, 1f], Of(MeshChannels.Of(mesh, was, was), "_c0")[..8]);
    }

    [Fact]
    public void APaintedColourIsTakenFromTheFileAndKeepsTheAlphaItHasNone()
    {
        ColorSet painted = new([new(0, 1, 0, 1), Resaved().Values[1], Resaved().Values[2]], false);
        float[] colours = Of(MeshChannels.Of(Mesh(colours: [painted]), Stored(), Stored()), "_c0");
        Assert.Equal([0f, 1f, 0f, 0.25f], colours[..4]);
        Assert.Equal(Of(Stored().Channels!, "_c0")[4..], colours[4..]);
    }

    [Fact]
    public void ASetTheFileLacksIsTakenFromTheNearestVertexOfTheReplacedObject()
    {
        Vector3[] moved = [new(1.1f, 0, 0), new(0, 1.1f, 0), new(-0.1f, 0, 0)];
        ImportedMesh mesh = new()
        {
            Name = "s", MaterialIndex = 0, Positions = moved, Normals = [], Uvs = [[new(9, 9), new(8, 8), new(7, 7)]], Colors = [], Influences = 0, BoneIndices = [], Weights = [], RigidBone = -1, Indices = [0, 1, 2],
        };
        Assert.Equal([0.3f, 0.4f, 0.5f, 0.6f, 0.1f, 0.2f], Of(MeshChannels.Of(mesh, Stored(), Stored()), "bake"));
    }

    [Fact]
    public void AMovedVertexIsKnownByItsTextureCoordinates()
    {
        Vector3[] moved = [new(5, 0, 0), new(5, 5, 0), new(0, 5, 0)];
        Assert.Equal(Of(Stored().Channels!, "_c0"), Of(MeshChannels.Of(Mesh(moved, [Resaved()]), Stored(), Stored()), "_c0"));
    }

    [Fact]
    public void ANewObjectTakesItsNamesFromTheObjectItIsLaidOutAfter()
    {
        Vector2[] light = [new(0.5f, 0.5f), new(0.6f, 0.6f), new(0.7f, 0.7f)], extra = [new(2, 2), new(3, 3), new(4, 4)];
        IReadOnlyList<VertexChannel> made = MeshChannels.Of(Mesh(further: [light, extra]), Stored(), null);
        Assert.Equal(["_c0", "bake", "_u1"], made.Select(c => c.Name));
        Assert.All(Of(made, "_c0"), v => Assert.Equal(1f, v));
        Assert.Equal([0.5f, 0.5f, 0.6f, 0.6f, 0.7f, 0.7f], Of(made, "bake"));
        // Without a set of its own the lightmap's follows the first coordinates.
        Assert.Equal([0f, 0f, 1f, 0f, 0f, 1f], Of(MeshChannels.Of(Mesh(), Stored(), null), "bake"));
    }

    [Fact]
    public void AModelWithNoObjectsGivesBothColourSetsWhite() => Assert.Equal(["_c0", "_c1"], MeshChannels.Of(Mesh(), null, null).Select(c => c.Name));

    [Fact]
    public void TheWhiteSetAToolPutsBeforeTheColoursIsLeftOut()
    {
        ColorSet white = new([Vector4.One, Vector4.One, Vector4.One], true);
        Assert.Equal(Of(Stored().Channels!, "_c0"), Of(MeshChannels.Of(Mesh(colours: [white, Resaved()]), Stored(), Stored()), "_c0"));
    }
}
