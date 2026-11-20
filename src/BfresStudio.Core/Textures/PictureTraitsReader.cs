namespace BfresStudio;

/// <summary>Measures a picture for <see cref="PictureTraits"/>.</summary>
/// <remarks>
/// The picture is first made small, by averaging two by two as often as it takes to bring its sides to 128 pixels or fewer (what the game's own mip chain does), so that what is measured does not depend on the size it
/// was drawn at. The tool that learns the rules measures the games' own textures the same way, from the smallest of their mip levels that is not larger than 128.
/// </remarks>
public static class PictureTraitsReader
{
    public const int Side = 128;

    public static PictureTraits Measure(byte[] rgba, int width, int height)
    {
        while (Math.Max(width, height) > Side && width > 1 && height > 1) (rgba, width, height) = Halve(rgba, width, height);
        int pixels = width * height, seen = pixels, grey = 0, alpha = 0, bluish = 0, noBlue = 0;
        if (pixels == 0) return new PictureTraits(false, false, false);
        double[] luma = new double[pixels];
        double colour = 0;
        for (int p = 0; p < pixels; p++)
        {
            byte r = rgba[p * 4], g = rgba[p * 4 + 1], b = rgba[p * 4 + 2], a = rgba[p * 4 + 3];
            if (a < 250) alpha++;
            if (Math.Abs(r - g) <= 4 && Math.Abs(g - b) <= 4) grey++;
            // A tangent-space normal map is violet-blue (x and y near the middle, z high) or, in the two-channel kind, has no blue.
            if (b > 170 && Math.Abs(r - 128) < 70 && Math.Abs(g - 128) < 70) bluish++;
            if (b < 24) noBlue++;
            luma[p] = 0.299 * r + 0.587 * g + 0.114 * b;
            colour += Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
        }

        double mean = luma.Average(), variance = luma.Sum(l => (l - mean) * (l - mean)) / pixels;
        (double edges, int pairs, int flat) = Edges(luma, width, height);
        double coarse = 0;
        if (width >= 2 && height >= 2)
        {
            double[] half = new double[(width / 2) * (height / 2)];
            for (int y = 0; y < height / 2; y++)
                for (int x = 0; x < width / 2; x++)
                    half[y * (width / 2) + x] = (luma[2 * y * width + 2 * x] + luma[2 * y * width + 2 * x + 1] + luma[(2 * y + 1) * width + 2 * x] + luma[(2 * y + 1) * width + 2 * x + 1]) / 4;
            (double e, int n, _) = Edges(half, width / 2, height / 2);
            coarse = n == 0 ? 0 : e / n * 8;
        }

        // A little alpha (an antialiased edge) is not worth a format: a twentieth of the picture is.
        bool hasAlpha = alpha * 20 > seen;
        bool isGrey = grey * 100 >= seen * 99;
        bool normal = bluish * 100 >= seen * 85 || (noBlue * 100 >= seen * 90 && !isGrey);
        return new PictureTraits(hasAlpha, isGrey, normal, pairs == 0 ? 0 : (int)Math.Round(edges / pairs * 8), (int)Math.Round(Math.Sqrt(variance)), (int)Math.Round(colour / pixels), alpha * 1000 / seen, (int)Math.Round(coarse), pairs == 0 ? 0 : flat * 1000 / pairs);
    }

    // The summed brightness difference between neighbouring pixels, how many pairs there are, and how many differ by two or less.
    private static (double Sum, int Pairs, int Flat) Edges(double[] luma, int width, int height)
    {
        double sum = 0;
        int pairs = 0, flat = 0;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (x + 1 < width) { double d = Math.Abs(luma[y * width + x] - luma[y * width + x + 1]); sum += d; pairs++; if (d <= 2) flat++; }
                if (y + 1 < height) { double d = Math.Abs(luma[y * width + x] - luma[(y + 1) * width + x]); sum += d; pairs++; if (d <= 2) flat++; }
            }

        return (sum, pairs, flat);
    }

    private static (byte[], int, int) Halve(byte[] rgba, int width, int height)
    {
        int w = Math.Max(1, width / 2), h = Math.Max(1, height / 2);
        byte[] result = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                for (int c = 0; c < 4; c++)
                {
                    int sum = 0, count = 0;
                    for (int dy = 0; dy < 2; dy++)
                        for (int dx = 0; dx < 2; dx++)
                        {
                            int sx = Math.Min(width - 1, x * 2 + dx), sy = Math.Min(height - 1, y * 2 + dy);
                            sum += rgba[(sy * width + sx) * 4 + c];
                            count++;
                        }

                    result[(y * w + x) * 4 + c] = (byte)((sum + count / 2) / count);
                }

        return (result, w, h);
    }
}
