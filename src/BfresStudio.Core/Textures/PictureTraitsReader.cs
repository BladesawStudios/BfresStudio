namespace BfresStudio;

/// <summary>Measures a picture for <see cref="PictureTraits"/>.</summary>
public static class PictureTraitsReader
{
    /// <summary>Looks at up to about 16,000 evenly spread pixels of an RGBA8 picture.</summary>
    public static PictureTraits Measure(byte[] rgba, int width, int height)
    {
        int pixels = width * height, step = Math.Max(1, pixels / 16384), seen = 0, grey = 0, alpha = 0, bluish = 0, noBlue = 0;
        for (int p = 0; p < pixels; p += step, seen++)
        {
            byte r = rgba[p * 4], g = rgba[p * 4 + 1], b = rgba[p * 4 + 2], a = rgba[p * 4 + 3];
            if (a < 250) alpha++;
            if (Math.Abs(r - g) <= 4 && Math.Abs(g - b) <= 4) grey++;
            // A tangent-space normal map is violet-blue (x and y near the middle, z high) or, in the two-channel kind, has no blue.
            if (b > 170 && Math.Abs(r - 128) < 70 && Math.Abs(g - 128) < 70) bluish++;
            if (b < 24) noBlue++;
        }

        if (seen == 0) return new PictureTraits(false, false, false);
        // A little alpha (an antialiased edge) is not worth a format: a twentieth of the picture is.
        bool hasAlpha = alpha * 20 > seen;
        bool isGrey = grey * 100 >= seen * 99;
        bool normal = bluish * 100 >= seen * 85 || (noBlue * 100 >= seen * 90 && !isGrey);
        return new PictureTraits(hasAlpha, isGrey, normal);
    }
}
