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

    // The triangle that says whether a row's contents are shown under it.
    public static void Disclosure(ImDrawListPtr draw, Vector2 c, bool open, uint color)
    {
        if (open) draw.AddTriangleFilled(c + new Vector2(-4, -2), c + new Vector2(4, -2), c + new Vector2(0, 3), color);
        else draw.AddTriangleFilled(c + new Vector2(-2, -4), c + new Vector2(-2, 4), c + new Vector2(3, 0), color);
    }

    public static void PlayPause(ImDrawListPtr draw, Vector2 c, bool playing, uint color)
    {
        if (!playing)
        {
            draw.AddTriangleFilled(c + new Vector2(-3.5f, -5.5f), c + new Vector2(-3.5f, 5.5f), c + new Vector2(5.5f, 0), color);
            return;
        }

        draw.AddRectFilled(c + new Vector2(-4.5f, -5f), c + new Vector2(-1.5f, 5f), color);
        draw.AddRectFilled(c + new Vector2(1.5f, -5f), c + new Vector2(4.5f, 5f), color);
    }

    // A triangle against a bar, pointing back (-1) or on (1).
    public static void Step(ImDrawListPtr draw, Vector2 c, int direction, uint color)
    {
        float d = direction;
        draw.AddTriangleFilled(c + new Vector2(-4f * d, -4.5f), c + new Vector2(-4f * d, 4.5f), c + new Vector2(2.5f * d, 0), color);
        draw.AddLine(c + new Vector2(4f * d, -4.5f), c + new Vector2(4f * d, 4.5f), color, 1.8f);
    }

    // Most of a ring with an arrow head at its open end.
    public static void Loop(ImDrawListPtr draw, Vector2 c, uint color)
    {
        draw.PathArcTo(c, 5.5f, 0.5f, MathF.Tau - 0.5f, 20);
        draw.PathStroke(color, ImDrawFlags.None, 1.4f);
        Vector2 end = c + new Vector2(MathF.Cos(-0.5f), MathF.Sin(-0.5f)) * 5.5f;
        draw.AddTriangleFilled(end + new Vector2(-3f, 0.5f), end + new Vector2(2.5f, -2.5f), end + new Vector2(2f, 3f), color);
    }

    public static void Cross(ImDrawListPtr draw, Vector2 c, uint color)
    {
        draw.AddLine(c + new Vector2(-4f, -4f), c + new Vector2(4f, 4f), color, 1.4f);
        draw.AddLine(c + new Vector2(-4f, 4f), c + new Vector2(4f, -4f), color, 1.4f);
    }

    public static void Chevron(ImDrawListPtr draw, Vector2 c, uint color)
    {
        draw.AddLine(c + new Vector2(-3.5f, -1.5f), c + new Vector2(0, 2f), color, 1.3f);
        draw.AddLine(c + new Vector2(0, 2f), c + new Vector2(3.5f, -1.5f), color, 1.3f);
    }

    /// <summary>An eye (Lucide-style): open when shown, broken with a diagonal slash when hidden.</summary>
    public static void Eye(ImDrawListPtr draw, Vector2 c, bool shown, uint color)
    {
        const float s = 16f / 24f;
        Vector2 P(float x, float y) => c + new Vector2((x - 12f) * s, (y - 12f) * s);

        if (shown)
        {
            draw.AddBezierCubic(P(2f, 12f), P(5.6f, 5.2f), P(18.4f, 5.2f), P(22f, 12f), color, 1.35f, 16);
            draw.AddBezierCubic(P(2f, 12f), P(5.6f, 18.8f), P(18.4f, 18.8f), P(22f, 12f), color, 1.35f, 16);
            draw.AddCircle(c, 3f * s, color, 16, 1.35f);
            return;
        }

        draw.AddBezierCubic(P(10.7f, 5.1f), P(15.6f, 4.6f), P(19.6f, 7.6f), P(22f, 12f), color, 1.35f, 12);
        draw.AddBezierCubic(P(22f, 12f), P(21.5f, 13.0f), P(21.0f, 14.0f), P(20.5f, 14.8f), color, 1.35f, 6);
        draw.AddBezierCubic(P(2f, 12f), P(3.2f, 9.7f), P(4.8f, 7.9f), P(6.5f, 6.8f), color, 1.35f, 8);
        draw.AddBezierCubic(P(2f, 12f), P(5.5f, 18.5f), P(12.2f, 20.4f), P(17.5f, 17.5f), color, 1.35f, 14);
        Vector2[] arc = new Vector2[9];
        for (int i = 0; i < arc.Length; i++)
        {
            float a = MathF.PI * (0.25f + i / (float)(arc.Length - 1));
            arc[i] = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (3f * s);
        }

        draw.AddPolyline(ref arc[0], arc.Length, color, ImDrawFlags.None, 1.35f);
        draw.AddLine(P(3f, 3f), P(21f, 21f), color, 1.45f);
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
