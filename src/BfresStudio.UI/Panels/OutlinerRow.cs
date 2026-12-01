using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>What a row of the outliner stands for, which gives it its glyph and tint.</summary>
/// <remarks>The archive and its models share a tint; groups, meshes and bones each have their own.</remarks>
internal enum OutlinerGlyph { Archive, Model, Group, Mesh, Bone }

/// <summary>What a click on a row of the outliner hit.</summary>
/// <remarks>A click on the eye is only that; any other click is Clicked, and Toggled with it when it asks the row to open or close.</remarks>
internal readonly record struct OutlinerHit(bool Clicked, bool Toggled, bool Eye);

/// <summary>One row of the outliner's tree, the full width of the area.</summary>
/// <remarks>
/// It draws the disclosure triangle (for a row that can open), a glyph, the name cut to fit, a dim detail at the right and an eye. The tooltip is the full text. A row that can open and can also be selected
/// opens only from a click by its triangle.
/// </remarks>
internal static class OutlinerRow
{
    public const float Indent = 14f;

    // Open is null for a row that cannot open, and eye -1 for a row without one.
    public static OutlinerHit Draw(int depth, string id, OutlinerGlyph glyph, string label, string? detail, bool? open, bool selected, string? tip, bool dim = false, bool selectable = false, int eye = -1)
    {
        float height = Theme.RowHeight, width = ImGui.GetContentRegionAvail().X;
        Vector2 min = ImGui.GetCursorScreenPos(), max = min + new Vector2(width, height);
        bool clicked = ImGui.InvisibleButton(id, new Vector2(width, height));
        bool hot = ImGui.IsItemHovered();
        Vector2 eyeAt = new(max.X - 14f, (min.Y + max.Y) / 2f);
        bool eyeHit = clicked && eye >= 0 && Vector2.Distance(ImGui.GetMousePos(), eyeAt) < 10f;
        if (eyeHit) clicked = false;
        float arrowEdge = min.X + 4f + depth * Indent + 16f;
        bool toggled = clicked && open is not null && (!selectable || ImGui.GetMousePos().X < arrowEdge);
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        Backdrop(draw, min, max, depth, selected, hot);

        float left = min.X + 4f + depth * Indent, middle = (min.Y + max.Y) / 2f;
        uint text = ImGui.GetColorU32(selected ? Theme.TextBright : dim ? Theme.TextDim : Theme.Text), faint = ImGui.GetColorU32(Theme.TextDim);
        if (open is { } isOpen) Icons.Arrow(draw, new Vector2(left + 7f, middle), isOpen, hot || selected ? text : faint);
        Icon(draw, glyph, new Vector2(left + 23f, middle), ImGui.GetColorU32(selected ? Theme.TextBright : Tint(glyph, dim)));
        float textX = left + 37f, detailWidth = detail is null ? 0f : ImGui.CalcTextSize(detail).X, room = max.X - (eye >= 0 ? 26f : 8f) - detailWidth - (detail is null ? 0f : 8f) - textX;
        string shown = Props.Elide(label, room);
        float textY = middle - ImGui.GetTextLineHeight() / 2f;
        draw.AddText(new Vector2(textX, textY), text, shown);
        if (eye >= 0 && (hot || eye != 1 || selected)) Icons.Eye(draw, eyeAt, eye != 0, ImGui.GetColorU32(selected ? Theme.TextBright : eye == 0 ? Theme.TextDim : eye == 2 ? Theme.Text with { W = 0.45f } : Theme.Text with { W = 0.75f }));
        if (detail is not null) draw.AddText(new Vector2(max.X - (eye >= 0 ? 26f : 8f) - detailWidth, textY), selected ? ImGui.GetColorU32(Theme.TextBright with { W = 0.8f }) : faint, detail);
        if (hot && (tip is not null || shown != label)) ImGui.SetTooltip(tip ?? label);
        return new OutlinerHit(clicked, toggled, eyeHit);
    }

    // The highlight, and guide lines, one for each level above this row, so the nesting reads at a glance.
    private static void Backdrop(ImDrawListPtr draw, Vector2 min, Vector2 max, int depth, bool selected, bool hot)
    {
        if (selected) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Accent with { W = 0.75f }), Theme.WidgetRounding);
        else if (hot) draw.AddRectFilled(min, max, ImGui.GetColorU32(Theme.Hex(0x333333)), Theme.WidgetRounding);
        for (int level = 1; level < depth; level++)
        {
            float x = min.X + 4f + level * Indent + 1f;
            draw.AddLine(new Vector2(x, min.Y), new Vector2(x, max.Y), ImGui.GetColorU32(Theme.Hex(0x303030)));
        }
    }

    private static void Icon(ImDrawListPtr draw, OutlinerGlyph glyph, Vector2 center, uint color)
    {
        switch (glyph)
        {
            case OutlinerGlyph.Archive: Icons.Archive(draw, center, color); break;
            case OutlinerGlyph.Model: Icons.Cube(draw, center, color); break;
            case OutlinerGlyph.Group: Icons.Cube(draw, center, color); break;
            case OutlinerGlyph.Mesh: Icons.Mesh(draw, center, color); break;
            default: Icons.Bone(draw, center, color); break;
        }
    }

    // Groups and the archive are tinted so the kinds of row tell apart: archive and model blue-grey, objects warm, bones cool.
    private static Vector4 Tint(OutlinerGlyph glyph, bool dim) => dim ? Theme.TextDim : glyph switch
    {
        OutlinerGlyph.Archive => Theme.Hex(0x9bb7e0),
        OutlinerGlyph.Model => Theme.Hex(0x9bb7e0),
        OutlinerGlyph.Group => Theme.Hex(0xb8b8b8),
        OutlinerGlyph.Mesh => Theme.Hex(0xe0a96a),
        _ => Theme.Hex(0x8fcf9a),
    };
}
