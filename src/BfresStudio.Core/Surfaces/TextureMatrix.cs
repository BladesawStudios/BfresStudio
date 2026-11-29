using System.Numerics;

namespace BfresStudio;

/// <summary>The matrix a game lays a texture on a shape through, made from the mode, scale, turn and shift a material stores.</summary>
/// <remarks>
/// The matrix takes a texture coordinate of the shape to the place the texture is read at, turning and scaling about the middle of the coordinates. Mode 0 is Maya's convention and mode 1 3ds Max's, which
/// differ in which way a shift goes; any other mode is laid as mode 0. The turn is in radians.
/// </remarks>
public static class TextureMatrix
{
    public const int Max = 1;

    public static Matrix3x2 Of(int mode, Vector2 scale, float turn, Vector2 shift)
    {
        var (sin, cos) = MathF.SinCos(turn);
        float x, y;
        if (mode == Max)
        {
            x = scale.X * sin * (shift.Y - 0.5f) - scale.X * cos * (shift.X + 0.5f) + 0.5f;
            y = scale.Y * sin * (shift.X + 0.5f) + scale.Y * cos * (shift.Y - 0.5f) + 0.5f;
        }
        else
        {
            float half = 0.5f * sin - 0.5f;
            x = scale.X * (-0.5f * cos - half - shift.X);
            y = scale.Y * (-0.5f * cos + half + shift.Y) + 1f;
        }

        return new Matrix3x2(scale.X * cos, -scale.Y * sin, scale.X * sin, scale.Y * cos, x, y);
    }
}
