namespace BfresStudio.Import.Tests;

public sealed class MipChainTests
{
    private static byte[] Checker(int size, byte a, byte b)
    {
        byte[] rgba = new byte[size * size * 4];
        for (int i = 0; i < size * size; i++)
        {
            byte v = (i % size + i / size) % 2 == 0 ? a : b;
            (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = (v, v, v, 255);
        }

        return rgba;
    }

    [Theory]
    [InlineData(64, 64, 7)]
    [InlineData(5, 3, 3)]
    [InlineData(1, 1, 1)]
    [InlineData(312, 48, 9)]
    public void EveryLevelHalvesRoundingDownToOnePixel(int width, int height, int count)
    {
        byte[] rgba = new byte[width * height * 4];
        Array.Fill(rgba, (byte)200);
        List<byte[]> chain = MipChain.Build(rgba, width, height, width, height, count, MipMode.Colour, false);
        Assert.Equal(count, chain.Count);
        for (int i = 0; i < count; i++)
        {
            int w = Math.Max(1, width >> i), h = Math.Max(1, height >> i);
            Assert.Equal(w * h * 4, chain[i].Length);
            Assert.All(chain[i], v => Assert.Equal(200, v));
        }
    }

    // Half the light is 188 in sRGB, 128 as data.
    [Fact]
    public void ColourIsAveragedInLinearLightAndDataAsStored()
    {
        byte[] rgba = Checker(8, 0, 255);
        byte[] colour = MipChain.Build(rgba, 8, 8, 8, 8, 4, MipMode.Colour, true)[3];
        Assert.InRange(colour[0], 182, 194);
        byte[] data = MipChain.Build(rgba, 8, 8, 8, 8, 4, MipMode.Data, false)[3];
        Assert.InRange(data[0], 124, 131);
        byte[] plainColour = MipChain.Build(rgba, 8, 8, 8, 8, 4, MipMode.Colour, false)[3];
        Assert.InRange(plainColour[0], 124, 131);
    }

    [Fact]
    public void OpacityWeightsColourAndADataAlphaDoesNot()
    {
        byte[] rgba = new byte[2 * 2 * 4];
        for (int i = 0; i < 4; i++) (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = i % 2 == 0 ? ((byte)255, (byte)0, (byte)0, (byte)255) : ((byte)0, (byte)255, (byte)0, (byte)0);
        byte[] opacity = MipChain.Build(rgba, 2, 2, 2, 2, 2, MipMode.ColourAlpha, false)[1];
        Assert.Equal((255, 0, 0), (opacity[0], opacity[1], opacity[2]));
        Assert.InRange(opacity[3], 126, 129);
        byte[] data = MipChain.Build(rgba, 2, 2, 2, 2, 2, MipMode.Data, false)[1];
        Assert.InRange(data[0], 126, 129);
        Assert.InRange(data[1], 126, 129);
    }

    // Thin cut-outs must keep their coverage at lower mips.
    [Fact]
    public void ACutoutKeepsItsCoverageDownTheChain()
    {
        const int size = 64;
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                double d = Math.Sqrt((x - 31.5) * (x - 31.5) + (y - 31.5) * (y - 31.5));
                int o = (y * size + x) * 4;
                (rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]) = (0, 200, 0, d is >= 19 and <= 21 ? (byte)255 : (byte)0);
            }

        static int Passing(byte[] level) { int n = 0; for (int o = 3; o < level.Length; o += 4) if (level[o] >= 128) n++; return n; }
        List<byte[]> chain = MipChain.Build(rgba, size, size, size, size, 4, MipMode.ColourAlpha, true);
        double first = Passing(chain[0]) / (double)(size * size);
        double last = Passing(chain[3]) / 64.0;
        Assert.True(first > 0.03);
        Assert.InRange(last, first * 0.6, first * 1.6);

        byte[] ramp = new byte[size * size * 4];
        for (int i = 0; i < size * size; i++) ramp[i * 4 + 3] = (byte)(i % size * 255 / (size - 1));
        Assert.False(MipChain.IsCutout(Enumerable.Range(0, size * size).Select(i => ramp[i * 4 + 3] / 255f).ToArray()));
    }

    [Theory]
    [InlineData(MipMode.NormalXY)]
    [InlineData(MipMode.NormalXA)]
    public void NormalsStayUnitLengthDownTheChain(MipMode mode)
    {
        const int size = 16;
        byte[] rgba = new byte[size * size * 4];
        Random random = new(3);
        for (int i = 0; i < size * size; i++)
        {
            float x = (float)(random.NextDouble() * 1.2 - 0.6), y = (float)(random.NextDouble() * 1.2 - 0.6);
            byte r = (byte)Math.Round((x * 0.5f + 0.5f) * 255f), g = (byte)Math.Round((y * 0.5f + 0.5f) * 255f);
            if (mode == MipMode.NormalXY) (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = (r, g, 0, 255);
            else (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = (r, r, r, g);
        }

        List<byte[]> chain = MipChain.Build(rgba, size, size, size, size, 5, mode, false);
        for (int level = 1; level < chain.Count; level++)
            for (int o = 0; o < chain[level].Length; o += 4)
            {
                float x = chain[level][o] / 255f * 2f - 1f, y = (mode == MipMode.NormalXY ? chain[level][o + 1] : chain[level][o + 3]) / 255f * 2f - 1f;
                // x and y can't exceed length one.
                Assert.True(x * x + y * y <= 1.02f, $"level {level} pixel {o / 4}: ({x}, {y})");
                if (mode == MipMode.NormalXA) Assert.Equal(chain[level][o], chain[level][o + 1]);
            }

        // Averaged noise must come out nearly flat, not steeper after renormalising.
        byte[] top = chain[^1];
        Assert.InRange(top[0], 90, 165);
    }

    [Fact]
    public void APictureKeptAtItsSizeKeepsTheColourUnderClearPixels()
    {
        byte[] rgba = [200, 100, 50, 0, 10, 20, 30, 255, 40, 50, 60, 128, 70, 80, 90, 0];
        Assert.Equal(rgba, MipChain.Build(rgba, 2, 2, 2, 2, 2, MipMode.ColourAlpha, true)[0]);
    }

    [Fact]
    public void ASizeChangeComesBeforeTheChain()
    {
        byte[] rgba = Checker(16, 40, 40);
        List<byte[]> chain = MipChain.Build(rgba, 16, 16, 8, 4, 4, MipMode.Colour, false);
        Assert.Equal([8 * 4 * 4, 4 * 2 * 4, 2 * 1 * 4, 1 * 1 * 4], chain.Select(c => c.Length));
        Assert.All(chain[^1], v => Assert.True(v is 40 or 255));
    }
}
