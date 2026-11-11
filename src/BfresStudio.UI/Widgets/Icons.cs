using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Small line icons drawn straight into a draw list, so they take the text colour and stay sharp at any scale.</summary>
/// <remarks>Each icon is centred on a point and fits a square about 16 pixels across. The four shading icons are a sphere drawn the way each render mode draws it.</remarks>
public static class Icons
{
    public const float Size = 8f;

    /// <summary>Draws the sphere icon for a render mode: wire mesh, plain clay, checkered texture or lit with a highlight.</summary>
    public static void Shading(ImDrawListPtr draw, Vector2 c, RenderMode mode, uint color)
    {
        float r = Size;
        switch (mode)
        {
            case RenderMode.Wireframe:
                draw.AddCircle(c, r, color, 24, 1.3f);
                Ellipse(draw, c, r * 0.45f, r, color);
                Ellipse(draw, c, r, r * 0.4f, color);
                break;
            case RenderMode.Clay:
                draw.AddCircleFilled(c, r, Fade(color, 0.55f), 24);
                draw.AddCircleFilled(c + new Vector2(-r * 0.3f, -r * 0.3f), r * 0.45f, Fade(color, 0.35f), 16);
                draw.AddCircle(c, r, color, 24, 1.2f);
                break;
            case RenderMode.Textured:
                draw.AddCircleFilled(c, r, Fade(color, 0.3f), 24);
                Quadrant(draw, c, r, 180f, 270f, Fade(color, 0.85f));
                Quadrant(draw, c, r, 0f, 90f, Fade(color, 0.85f));
                draw.AddCircle(c, r, color, 24, 1.2f);
                break;
            default:
                draw.AddCircleFilled(c, r, color, 24);
                Quadrant(draw, c, r, -20f, 100f, 0x66000000);
                draw.AddCircleFilled(c + new Vector2(-r * 0.35f, -r * 0.35f), r * 0.22f, 0xFFFFFFFF, 12);
                break;
        }
    }

    /// <summary>Two overlapping rings: the overlays menu.</summary>
    public static void Overlays(ImDrawListPtr draw, Vector2 c, uint color)
    {
        draw.AddCircle(c + new Vector2(-3.5f, 0), 6f, color, 20, 1.3f);
        draw.AddCircle(c + new Vector2(3.5f, 0), 6f, color, 20, 1.3f);
    }

    public static void Chevron(ImDrawListPtr draw, Vector2 c, uint color)
    {
        draw.AddLine(c + new Vector2(-3.5f, -1.5f), c + new Vector2(0, 2f), color, 1.3f);
        draw.AddLine(c + new Vector2(0, 2f), c + new Vector2(3.5f, -1.5f), color, 1.3f);
    }

    private static void Ellipse(ImDrawListPtr draw, Vector2 c, float rx, float ry, uint color)
    {
        Vector2[] points = new Vector2[28];
        for (int i = 0; i < points.Length; i++)
        {
            float a = i * MathF.PI * 2f / points.Length;
            points[i] = c + new Vector2(MathF.Cos(a) * rx, MathF.Sin(a) * ry);
        }

        draw.AddPolyline(ref points[0], points.Length, color, ImDrawFlags.Closed, 1.1f);
    }

    // A pie slice of the circle between two angles in degrees, filled.
    private static void Quadrant(ImDrawListPtr draw, Vector2 c, float r, float from, float to, uint color)
    {
        const int steps = 8;
        Vector2[] points = new Vector2[steps + 2];
        points[0] = c;
        for (int i = 0; i <= steps; i++)
        {
            float a = float.DegreesToRadians(from + (to - from) * i / steps);
            points[i + 1] = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
        }

        draw.AddConvexPolyFilled(ref points[0], points.Length, color);
    }

    private static uint Fade(uint color, float alpha)
    {
        uint a = (uint)((color >> 24 & 0xff) * alpha);
        return (color & 0x00ffffff) | a << 24;
    }
}
