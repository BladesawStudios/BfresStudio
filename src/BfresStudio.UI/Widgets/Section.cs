using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>A collapsible panel inside an area, with a title bar and a slightly darker body, like a panel of Blender's properties editor.</summary>
/// <remarks>
/// Use it in a <c>using</c> and draw the body only when <see cref="Open"/> is true. Whether it is open lives in ImGui's per-window storage, keyed by the title, so it survives frames
/// without a field in the caller. The body background is drawn behind the content on a separate draw channel once the content's height is known.
/// </remarks>
public readonly struct Section : IDisposable
{
    private const float TitleHeight = 24f, Inset = 8f;

    private readonly ImDrawListPtr _draw;
    private readonly Vector2 _bodyStart;
    private readonly float _width;

    public bool Open { get; }

    private Section(bool open, ImDrawListPtr draw, Vector2 bodyStart, float width)
    {
        Open = open;
        _draw = draw;
        _bodyStart = bodyStart;
        _width = width;
    }

    public static Section Begin(string title, bool defaultOpen = true)
    {
        uint id = ImGui.GetID(title);
        ImGuiStoragePtr storage = ImGui.GetStateStorage();
        bool open = storage.GetInt(id, defaultOpen ? 1 : 0) != 0;
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        Vector2 min = ImGui.GetCursorScreenPos();
        float width = ImGui.GetContentRegionAvail().X;
        Vector2 max = min + new Vector2(width, TitleHeight);

        ImGui.SetCursorScreenPos(min);
        if (ImGui.InvisibleButton("##section" + title, new Vector2(width, TitleHeight))) storage.SetInt(id, open ? 0 : 1);
        bool hovered = ImGui.IsItemHovered();
        uint fill = ImGui.GetColorU32(hovered ? Theme.Hex(0x383838) : Theme.Section);
        draw.AddRectFilled(min, max, fill, Theme.WidgetRounding, open ? ImDrawFlags.RoundCornersTop : ImDrawFlags.RoundCornersAll);
        DrawArrow(draw, min + new Vector2(12, TitleHeight / 2f), open);
        ImGui.PushFont(Fonts.Strong);
        draw.AddText(min + new Vector2(24, (TitleHeight - ImGui.GetFontSize()) / 2f), ImGui.GetColorU32(Theme.TextBright), title);
        ImGui.PopFont();

        ImGui.SetCursorScreenPos(new Vector2(min.X, max.Y));
        if (!open) return new Section(false, draw, max, width);

        draw.ChannelsSplit(2);
        draw.ChannelsSetCurrent(1);
        ImGui.SetCursorScreenPos(new Vector2(min.X + Inset, max.Y + Inset));
        ImGui.BeginGroup();
        ImGui.PushItemWidth(width - Inset * 2f);
        return new Section(true, draw, max, width);
    }

    public void Dispose()
    {
        if (!Open)
        {
            ImGui.Dummy(new Vector2(0, 6));
            return;
        }

        ImGui.PopItemWidth();
        ImGui.EndGroup();
        Vector2 end = new(_bodyStart.X + _width, ImGui.GetItemRectMax().Y + Inset);
        _draw.ChannelsSetCurrent(0);
        _draw.AddRectFilled(_bodyStart, end, ImGui.GetColorU32(Theme.SectionBody), Theme.WidgetRounding, ImDrawFlags.RoundCornersBottom);
        _draw.ChannelsMerge();
        ImGui.SetCursorScreenPos(new Vector2(_bodyStart.X, end.Y));
        ImGui.Dummy(new Vector2(_width, 6));
    }

    private static void DrawArrow(ImDrawListPtr draw, Vector2 centre, bool open)
    {
        uint color = ImGui.GetColorU32(Theme.TextDim);
        if (open) draw.AddTriangleFilled(centre + new Vector2(-4, -2), centre + new Vector2(4, -2), centre + new Vector2(0, 3), color);
        else draw.AddTriangleFilled(centre + new Vector2(-2, -4), centre + new Vector2(-2, 4), centre + new Vector2(3, 0), color);
    }
}
