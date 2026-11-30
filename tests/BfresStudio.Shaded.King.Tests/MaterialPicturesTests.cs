namespace BfresStudio.Shaded.King.Tests;

public sealed class MaterialPicturesTests
{
    private static ShadedFrame Frame() => new(1, 1, new byte[4]);

    [Fact]
    public void APictureIsAskedForOnceForEachStamp()
    {
        MaterialPictures<string, int> pictures = new();
        Assert.True(pictures.Ask("mat", 1));
        Assert.False(pictures.Ask("mat", 1));
        Assert.True(pictures.Ask("mat", 2));
        Assert.True(pictures.Ask("other", 2));
    }

    [Fact]
    public void APictureStaysUntilANewerOneIsDrawn()
    {
        MaterialPictures<string, int> pictures = new();
        ShadedFrame first = Frame(), second = Frame();
        Assert.Null(pictures.Latest("mat"));
        pictures.Keep("mat", 1, first);
        pictures.Ask("mat", 2);
        Assert.Equal((1, first), pictures.Latest("mat"));
        pictures.Keep("mat", 2, second);
        Assert.Equal((2, second), pictures.Latest("mat"));
        pictures.Clear();
        Assert.Null(pictures.Latest("mat"));
        Assert.True(pictures.Ask("mat", 2));
    }
}
