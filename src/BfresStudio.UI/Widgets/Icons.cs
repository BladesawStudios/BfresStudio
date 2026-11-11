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

    /// <summary>An eye: open when shown, struck through when hidden.</summary>
    public static void Eye(ImDrawListPtr draw, Vector2 c, bool shown, uint color)
    {
        const int Steps = 12;
        for (int i = 0; i < Steps; i++)
        {
            float a = -1f + 2f * i / Steps, b = -1f + 2f * (i + 1) / Steps;
            float ya = 4f * (1f - a * a) * 0.5f, yb = 4f * (1f - b * b) * 0.5f;
            draw.AddLine(c + new Vector2(a * 6.5f, -ya), c + new Vector2(b * 6.5f, -yb), color, 1.3f);
            draw.AddLine(c + new Vector2(a * 6.5f, ya), c + new Vector2(b * 6.5f, yb), color, 1.3f);
        }

        if (shown) draw.AddCircleFilled(c, 2f, color, 10);
        else draw.AddLine(c + new Vector2(-6f, 5f), c + new Vector2(6f, -5f), color, 1.6f);
    }

    /// <summary>The disclosure triangle of a tree row: pointing down when open, right when closed.</summary>
    public static void Arrow(ImDrawListPtr draw, Vector2 c, bool open, uint color)
    {
        if (open) draw.AddTriangleFilled(c + new Vector2(-3.5f, -2f), c + new Vector2(3.5f, -2f), c + new Vector2(0, 2.5f), color);
        else draw.AddTriangleFilled(c + new Vector2(-2f, -3.5f), c + new Vector2(-2f, 3.5f), c + new Vector2(2.5f, 0), color);
    }

    /// <summary>A file box with a lid: the archive.</summary>
    public static void Archive(ImDrawListPtr draw, Vector2 c, uint color)
    {
        // A box with a solid lid and a latch: body tinted, lid and outline full colour.
        draw.AddRectFilled(c + new Vector2(-7f, -6f), c + new Vector2(7f, 6.5f), Fade(color, 0.28f), 2.5f);
        draw.AddRectFilled(c + new Vector2(-7f, -6f), c + new Vector2(7f, -2f), Fade(color, 0.85f), 2.5f, ImDrawFlags.RoundCornersTop);
        draw.AddRect(c + new Vector2(-7f, -6f), c + new Vector2(7f, 6.5f), color, 2.5f, ImDrawFlags.None, 1.3f);
        draw.AddRectFilled(c + new Vector2(-2.2f, 0f), c + new Vector2(2.2f, 2f), color, 1f);
    }

    /// <summary>A cube seen corner-on: a model.</summary>
    public static void Cube(ImDrawListPtr draw, Vector2 c, uint color)
    {
        // Three shaded faces, lightest on top, so it reads as a solid.
        const float r = 7.5f, h = r * 0.866f, s = r * 0.5f;
        Vector2 top = c + new Vector2(0, -r), ur = c + new Vector2(h, -s), lr = c + new Vector2(h, s), bottom = c + new Vector2(0, r), ll = c + new Vector2(-h, s), ul = c + new Vector2(-h, -s);
        Face(draw, [top, ur, c, ul], Fade(color, 0.95f));
        Face(draw, [ul, c, bottom, ll], Fade(color, 0.35f));
        Face(draw, [c, ur, lr, bottom], Fade(color, 0.6f));
        Vector2[] hex = [top, ur, lr, bottom, ll, ul];
        draw.AddPolyline(ref hex[0], 6, Fade(0xFF111111, 0.9f), ImDrawFlags.Closed, 1f);
        draw.AddLine(c, ul, 0xE6111111, 1f);
        draw.AddLine(c, ur, 0xE6111111, 1f);
        draw.AddLine(c, bottom, 0xE6111111, 1f);
    }

    /// <summary>A triangle with a vertex marked at each corner: a mesh.</summary>
    public static void Mesh(ImDrawListPtr draw, Vector2 c, uint color)
    {
        // A low-poly gem of two faces with a vertex marked at each corner; a kite, not a bare triangle, which reads as a warning sign.
        Vector2 top = c + new Vector2(0, -7f), left = c + new Vector2(-6.5f, 1.5f), right = c + new Vector2(6.5f, 1.5f), front = c + new Vector2(0, 7f);
        Face(draw, [top, left, front], Fade(color, 0.4f));
        Face(draw, [top, right, front], Fade(color, 0.8f));
        Vector2[] outline = [top, left, front, right];
        draw.AddPolyline(ref outline[0], 4, color, ImDrawFlags.Closed, 1.2f);
        draw.AddLine(top, front, color, 1f);
        foreach (Vector2 p in outline) draw.AddCircleFilled(p, 1.7f, color, 8);
    }

    /// <summary>A bone: a slanted shaft with a joint at each end.</summary>
    public static void Bone(ImDrawListPtr draw, Vector2 c, uint color)
    {
        // An octahedral bone, as in Blender: a tapered diamond from a round joint to a point.
        Vector2 head = c + new Vector2(-5f, 5f), tail = c + new Vector2(6f, -6f), along = Vector2.Normalize(tail - head), side = new Vector2(-along.Y, along.X);
        Vector2 waist = head + (tail - head) * 0.3f;
        Vector2[] body = [head, waist + side * 3.2f, tail, waist - side * 3.2f];
        Face(draw, body, Fade(color, 0.55f));
        draw.AddPolyline(ref body[0], 4, color, ImDrawFlags.Closed, 1.2f);
        draw.AddCircleFilled(head, 2.6f, color, 12);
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

    private static void Face(ImDrawListPtr draw, Vector2[] points, uint color) => draw.AddConvexPolyFilled(ref points[0], points.Length, color);

    private static uint Fade(uint color, float alpha)
    {
        uint a = (uint)((color >> 24 & 0xff) * alpha);
        return (color & 0x00ffffff) | a << 24;
    }
}
