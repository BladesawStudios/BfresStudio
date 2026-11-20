namespace BfresStudio.Import;

/// <summary>How the channels of a picture are to be averaged when it is made smaller.</summary>
public enum MipMode
{
    /// <summary>Colour with no alpha: each channel is averaged, in linear light when the texture is sRGB.</summary>
    Colour,

    /// <summary>Colour whose alpha is opacity: a transparent pixel's colour does not bleed into its neighbours, so colour is averaged weighted by alpha.</summary>
    ColourAlpha,

    /// <summary>Channels that hold data (masks, brightness, other values): each is averaged on its own, as stored.</summary>
    Data,

    /// <summary>A normal map kept as X in red and Y in green: the normals are averaged as vectors and made unit length again, so the lower levels do not go flat.</summary>
    NormalXY,

    /// <summary>A normal map kept as X in red and Y in alpha.</summary>
    NormalXA,

    /// <summary>A normal map kept as X, Y and Z in red, green and blue (as the games keep many of theirs in BC1).</summary>
    NormalXYZ,
}

/// <summary>Resizes a picture and makes its mip chain, each level from the one above it, with the channels averaged the way what they hold needs.</summary>
/// <remarks>
/// The filter is a triangle that widens as the picture shrinks, so every source pixel counts, with the edges clamped. Levels are kept as floats between steps so that rounding does not build up, and each is written
/// to 8 bits only for the encoder. Sizes halve rounding down, to a least one pixel, as the games' own chains do.
/// A cut-out picture (alpha that is nearly all opaque or clear, tested against a cutoff) would thin out as it shrinks, because averaging pulls its edges below the cutoff: the leaves of a tree turn to twigs at a distance. So the alpha
/// of each lower level is scaled until the share of pixels that pass the cutoff is the share the first level had (<see cref="PreserveCoverage"/>).
/// </remarks>
public static class MipChain
{
    private static readonly float[] SrgbToLinear = Enumerable.Range(0, 256).Select(i =>
    {
        float c = i / 255f;
        return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    }).ToArray();

    private static float LinearToSrgb(float v)
    {
        v = Math.Clamp(v, 0f, 1f);
        return v <= 0.0031308f ? v * 12.92f : 1.055f * MathF.Pow(v, 1f / 2.4f) - 0.055f;
    }

    /// <summary>The alpha a pixel needs for a cut-out test to pass it.</summary>
    public const float Cutoff = 0.5f;

    /// <summary>Whether the alpha of the picture (0 to 1, a value for each pixel) is a cut-out: some of it clear, some opaque, and little in between.</summary>
    public static bool IsCutout(IReadOnlyList<float> alpha)
    {
        if (alpha.Count == 0) return false;
        int clear = 0, solid = 0, between = 0;
        foreach (float a in alpha)
        {
            if (a < 0.1f) clear++;
            else if (a > 0.9f) solid++;
            else between++;
        }

        return clear * 50 >= alpha.Count && solid * 50 >= alpha.Count && between * 100 < alpha.Count * 20;
    }

    /// <summary>Scales the alpha of a level (and the premultiplied colour with it) so that the share of pixels at or above <see cref="Cutoff"/> is <paramref name="coverage"/>, as near as can be had.</summary>
    public static void PreserveCoverage(float[] level, float coverage)
    {
        int pixels = level.Length / 4;
        if (pixels == 0) return;
        float Share(float scale)
        {
            int n = 0;
            for (int o = 3; o < level.Length; o += 4) if (level[o] * scale >= Cutoff) n++;
            return n / (float)pixels;
        }

        float low = 0.25f, high = 8f;
        if (Share(1f) == coverage) return;
        for (int i = 0; i < 24; i++)
        {
            float mid = (low + high) / 2;
            if (Share(mid) < coverage) low = mid; else high = mid;
        }

        float scale = (low + high) / 2;
        for (int o = 0; o < level.Length; o += 4)
        {
            float a = level[o + 3], scaled = MathF.Min(1f, a * scale), factor = a > 1e-6f ? scaled / a : 0f;
            level[o] *= factor; level[o + 1] *= factor; level[o + 2] *= factor; level[o + 3] = scaled;
        }
    }

    private static float Coverage(float[] level)
    {
        int n = 0;
        for (int o = 3; o < level.Length; o += 4) if (level[o] >= Cutoff) n++;
        return n / (float)Math.Max(1, level.Length / 4);
    }

    /// <summary>The picture at <paramref name="width"/> by <paramref name="height"/> and then <paramref name="count"/> - 1 levels below it, as RGBA8.</summary>
    public static List<byte[]> Build(byte[] rgba, int sourceWidth, int sourceHeight, int width, int height, int count, MipMode mode, bool srgb)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        bool linear = srgb && mode is MipMode.Colour or MipMode.ColourAlpha;
        float[] level = ToFloats(rgba, sourceWidth * sourceHeight, mode, linear);
        if (sourceWidth != width || sourceHeight != height) level = Resize(level, sourceWidth, sourceHeight, width, height);
        List<byte[]> chain = [ToBytes(level, mode, linear)];
        float coverage = 0f;
        bool cutout = false;
        if (mode == MipMode.ColourAlpha)
        {
            float[] alpha = new float[level.Length / 4];
            for (int i = 0; i < alpha.Length; i++) alpha[i] = level[i * 4 + 3];
            cutout = IsCutout(alpha);
            coverage = Coverage(level);
        }

        int w = width, h = height;
        for (int i = 1; i < count; i++)
        {
            int nw = Math.Max(1, w >> 1), nh = Math.Max(1, h >> 1);
            level = Resize(level, w, h, nw, nh);
            if (mode is MipMode.NormalXY or MipMode.NormalXA or MipMode.NormalXYZ) Renormalize(level);
            if (cutout) PreserveCoverage(level, coverage);
            chain.Add(ToBytes(level, mode, linear));
            (w, h) = (nw, nh);
        }

        return chain;
    }

    // Four floats a pixel: colour (premultiplied when its alpha is opacity, in linear light when sRGB), data as 0..1, or a normal as x, y, z and the spare channel.
    private static float[] ToFloats(byte[] rgba, int pixels, MipMode mode, bool linear)
    {
        float[] f = new float[pixels * 4];
        for (int i = 0; i < pixels; i++)
        {
            int o = i * 4;
            switch (mode)
            {
                case MipMode.NormalXYZ:
                    (f[o], f[o + 1], f[o + 2], f[o + 3]) = (rgba[o] / 255f * 2f - 1f, rgba[o + 1] / 255f * 2f - 1f, rgba[o + 2] / 255f * 2f - 1f, rgba[o + 3] / 255f);
                    break;
                case MipMode.NormalXY:
                case MipMode.NormalXA:
                    float x = rgba[o] / 255f * 2f - 1f, y = (mode == MipMode.NormalXY ? rgba[o + 1] : rgba[o + 3]) / 255f * 2f - 1f;
                    float z = MathF.Sqrt(MathF.Max(0f, 1f - x * x - y * y));
                    (f[o], f[o + 1], f[o + 2]) = (x, y, z);
                    break;
                case MipMode.ColourAlpha:
                    float a = rgba[o + 3] / 255f;
                    for (int c = 0; c < 3; c++) f[o + c] = (linear ? SrgbToLinear[rgba[o + c]] : rgba[o + c] / 255f) * a;
                    f[o + 3] = a;
                    break;
                default:
                    for (int c = 0; c < 3; c++) f[o + c] = linear ? SrgbToLinear[rgba[o + c]] : rgba[o + c] / 255f;
                    f[o + 3] = rgba[o + 3] / 255f;
                    break;
            }
        }

        return f;
    }

    private static byte[] ToBytes(float[] f, MipMode mode, bool linear)
    {
        byte[] bytes = new byte[f.Length];
        static byte Byte(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255f), 0, 255);
        for (int o = 0; o < f.Length; o += 4)
        {
            switch (mode)
            {
                case MipMode.NormalXYZ:
                    (bytes[o], bytes[o + 1], bytes[o + 2], bytes[o + 3]) = (Byte(f[o] * 0.5f + 0.5f), Byte(f[o + 1] * 0.5f + 0.5f), Byte(f[o + 2] * 0.5f + 0.5f), Byte(f[o + 3]));
                    break;
                case MipMode.NormalXY:
                    (bytes[o], bytes[o + 1], bytes[o + 2], bytes[o + 3]) = (Byte(f[o] * 0.5f + 0.5f), Byte(f[o + 1] * 0.5f + 0.5f), 0, 255);
                    break;
                case MipMode.NormalXA:
                    byte x = Byte(f[o] * 0.5f + 0.5f);
                    (bytes[o], bytes[o + 1], bytes[o + 2], bytes[o + 3]) = (x, x, x, Byte(f[o + 1] * 0.5f + 0.5f));
                    break;
                case MipMode.ColourAlpha:
                    float a = f[o + 3];
                    for (int c = 0; c < 3; c++)
                    {
                        float v = a > 1e-6f ? f[o + c] / a : 0f;
                        bytes[o + c] = Byte(linear ? LinearToSrgb(v) : v);
                    }

                    bytes[o + 3] = Byte(a);
                    break;
                default:
                    for (int c = 0; c < 3; c++) bytes[o + c] = Byte(linear ? LinearToSrgb(f[o + c]) : f[o + c]);
                    bytes[o + 3] = Byte(f[o + 3]);
                    break;
            }
        }

        return bytes;
    }

    private static void Renormalize(float[] f)
    {
        for (int o = 0; o < f.Length; o += 4)
        {
            float length = MathF.Sqrt(f[o] * f[o] + f[o + 1] * f[o + 1] + f[o + 2] * f[o + 2]);
            if (length > 1e-6f) (f[o], f[o + 1], f[o + 2]) = (f[o] / length, f[o + 1] / length, f[o + 2] / length);
            else (f[o], f[o + 1], f[o + 2]) = (0f, 0f, 1f);
        }
    }

    // For each output position, the first input position and the weights of the triangle filter around it; shrinking widens the filter so every input pixel counts, enlarging is bilinear.
    private static (int[] First, float[][] Weights) Taps(int source, int target)
    {
        float scale = source / (float)target, radius = MathF.Max(1f, scale);
        int[] first = new int[target];
        float[][] weights = new float[target][];
        for (int i = 0; i < target; i++)
        {
            float centre = (i + 0.5f) * scale;
            int start = (int)MathF.Floor(centre - radius), end = (int)MathF.Ceiling(centre + radius);
            float[] w = new float[end - start + 1];
            float sum = 0f;
            for (int j = start; j <= end; j++)
            {
                w[j - start] = MathF.Max(0f, 1f - MathF.Abs(j + 0.5f - centre) / radius);
                sum += w[j - start];
            }

            if (sum <= 0f) { w[Math.Clamp((int)centre, start, end) - start] = 1f; sum = 1f; }
            for (int j = 0; j < w.Length; j++) w[j] /= sum;
            (first[i], weights[i]) = (start, w);
        }

        return (first, weights);
    }

    private static float[] Resize(float[] source, int width, int height, int newWidth, int newHeight)
    {
        (int[] firstX, float[][] weightsX) = Taps(width, newWidth);
        float[] wide = new float[newWidth * height * 4];
        Parallel.For(0, height, y =>
        {
            for (int x = 0; x < newWidth; x++)
            {
                float[] w = weightsX[x];
                for (int k = 0; k < w.Length; k++)
                {
                    int sx = Math.Clamp(firstX[x] + k, 0, width - 1);
                    for (int c = 0; c < 4; c++) wide[(y * newWidth + x) * 4 + c] += source[(y * width + sx) * 4 + c] * w[k];
                }
            }
        });

        (int[] firstY, float[][] weightsY) = Taps(height, newHeight);
        float[] result = new float[newWidth * newHeight * 4];
        Parallel.For(0, newHeight, y =>
        {
            float[] w = weightsY[y];
            for (int k = 0; k < w.Length; k++)
            {
                int sy = Math.Clamp(firstY[y] + k, 0, height - 1);
                for (int x = 0; x < newWidth * 4; x++) result[y * newWidth * 4 + x] += wide[sy * newWidth * 4 + x] * w[k];
            }
        });

        return result;
    }
}
