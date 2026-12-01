using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Labelled property rows in the layout of Blender's properties editor: the label on the left in a dim colour and the control filling the rest of the row.</summary>
/// <remarks>Each row pushes the label as its ID scope, so two panels may use the same label. The controls are flat fields with the theme's rounding; <see cref="Segmented"/> draws a row of joined options.</remarks>
public static class Props
{
    internal const float RightInset = 8f;

    // As of last frame, since the bar is drawn before the widget runs.
    private static readonly HashSet<uint> _dragging = [];

    public static bool Check(string label, ref bool value)
    {
        Row(label);
        ImGui.PushID(label);
        bool changed = ImGui.Checkbox("##value", ref value);
        ImGui.PopID();
        return changed;
    }

    public static bool Slider(string label, ref float value, float min, float max, string format = "%.1f")
    {
        Row(label);
        ImGui.PushID(label);
        float width = Math.Max(20f, ImGui.GetContentRegionAvail().X - RightInset), height = ImGui.GetFrameHeight();
        Vector2 origin = ImGui.GetCursorScreenPos(), corner = origin + new Vector2(width, height);
        uint id = ImGui.GetID("##value");
        bool active = _dragging.Contains(id), hot = active || ImGui.IsMouseHoveringRect(origin, corner);
        // Our own bar; ImGui's grab and frame are invisible.
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(origin, corner, ImGui.GetColorU32(hot ? Theme.FieldHover : Theme.Field), Theme.WidgetRounding);
        float fraction = max > min ? Math.Clamp((value - min) / (max - min), 0f, 1f) : 0f;
        if (fraction > 0f)
            draw.AddRectFilled(origin, new Vector2(origin.X + Math.Max(width * fraction, Theme.WidgetRounding * 2f), corner.Y), ImGui.GetColorU32(active ? Theme.AccentHover : hot ? Theme.Accent : Theme.AccentActive), Theme.WidgetRounding);
        if (active) draw.AddRect(origin, corner, ImGui.GetColorU32(Theme.TextBright with { W = 0.55f }), Theme.WidgetRounding);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.SliderGrab, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.SliderGrabActive, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Border, Vector4.Zero);
        ImGui.SetNextItemWidth(width);
        bool changed = ImGui.SliderFloat("##value", ref value, min, max, format);
        if (ImGui.IsItemActive()) _dragging.Add(id); else _dragging.Remove(id);
        ImGui.PopStyleColor(6);
        ImGui.PopID();
        return changed;
    }

    public static bool Drag(string label, ref float value, float speed, float min, float max, string format = "%.3f")
    {
        Row(label);
        ImGui.PushID(label);
        Fill();
        bool changed = ImGui.DragFloat("##value", ref value, speed, min, max, format);
        ImGui.PopID();
        return changed;
    }

    public static void Value(string label, string text)
    {
        Row(label);
        string shown = Fit(text, ImGui.GetContentRegionAvail().X - RightInset);
        ImGui.TextUnformatted(shown);
        if (shown != text && ImGui.IsItemHovered()) ImGui.SetTooltip(text);
    }

    // Text typed into active fields, by ID.
    private static readonly Dictionary<string, string> _typing = [];

    // Returns the new name on commit, else null.
    public static string? Editable(string label, string id, string current)
    {
        Row(label);
        return Field(id, current);
    }

    internal static string? Field(string id, string current)
    {
        string buffer = _typing.GetValueOrDefault(id, current);
        ImGui.SetNextItemWidth(-RightInset);
        bool enter = ImGui.InputText("##" + id, ref buffer, 128, ImGuiInputTextFlags.EnterReturnsTrue);
        bool left = ImGui.IsItemDeactivatedAfterEdit();
        if (ImGui.IsItemActive()) _typing[id] = buffer;
        else _typing.Remove(id);
        string typed = buffer.Trim();
        return (enter || left) && typed.Length > 0 && typed != current ? typed : null;
    }

    // Cut from the left, as the end matters; the tooltip has it all.
    public static void Clipped(string label, string text)
    {
        Row(label);
        string shown = Fit(text, ImGui.GetContentRegionAvail().X - RightInset);
        ImGui.TextUnformatted(shown);
        if (shown != text && ImGui.IsItemHovered()) ImGui.SetTooltip(text);
    }

    // Cuts from the left with dots to fit.
    public static string Fit(string text, float room)
    {
        int cut = 0;
        while (cut < text.Length - 4 && ImGui.CalcTextSize("..." + text[cut..]).X > room && ImGui.CalcTextSize(text).X > room) cut++;
        return cut == 0 ? text : "..." + text[cut..];
    }

    public static bool Segmented(string label, ref int selected, ReadOnlySpan<string> options)
    {
        Row(label);
        ImGui.PushID(label);
        bool changed = Strip(ImGui.GetContentRegionAvail().X - RightInset, ref selected, options);
        ImGui.PopID();
        return changed;
    }

    public static bool RenderModeRow(string label, ref RenderMode mode)
    {
        Row(label);
        ImGui.PushID(label);
        bool changed = ShadingStrip(ref mode);
        ImGui.PopID();
        return changed;
    }

    // The caller owns the ID scope.
    public static bool ShadingStrip(ref RenderMode mode, float segment = 32f)
    {
        Vector2 origin = ImGui.GetCursorScreenPos();
        float height = ImGui.GetFrameHeight();
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        RenderMode[] modes = Enum.GetValues<RenderMode>();
        bool changed = false;
        for (int i = 0; i < modes.Length; i++)
        {
            Vector2 min = origin + new Vector2(segment * i, 0), max = min + new Vector2(segment, height);
            ImGui.SetCursorScreenPos(min);
            if (ImGui.InvisibleButton("mode" + i, new Vector2(segment, height)) && mode != modes[i])
            {
                mode = modes[i];
                changed = true;
            }

            bool on = mode == modes[i], hot = ImGui.IsItemHovered();
            if (hot) Tooltip.Show(ViewportHeader.Label(modes[i]));
            ImDrawFlags corners = i == 0 ? ImDrawFlags.RoundCornersLeft : i == modes.Length - 1 ? ImDrawFlags.RoundCornersRight : ImDrawFlags.RoundCornersNone;
            draw.AddRectFilled(min, max, ImGui.GetColorU32(on ? Theme.Accent : hot ? Theme.ButtonHover : Theme.Button), Theme.WidgetRounding, corners);
            if (i > 0) draw.AddLine(min, new Vector2(min.X, max.Y), ImGui.GetColorU32(Theme.Outline));
            Icons.Shading(draw, (min + max) / 2f, modes[i], ImGui.GetColorU32(on ? Theme.TextBright : Theme.Text));
        }

        ImGui.SetCursorScreenPos(new Vector2(origin.X + segment * modes.Length, origin.Y));
        ImGui.Dummy(new Vector2(0, height));
        return changed;
    }

    // The caller owns the ID scope.
    public static bool Strip(float width, ref int selected, ReadOnlySpan<string> options, string[]? tips = null)
    {
        Vector2 origin = ImGui.GetCursorScreenPos();
        float height = ImGui.GetFrameHeight();
        float texts = options.ToArray().Sum(o => ImGui.CalcTextSize(o).X), pad = Math.Clamp((width - texts) / Math.Max(options.Length, 1), 3f, 26f);
        float[] weights = [.. options.ToArray().Select(o => ImGui.CalcTextSize(o).X + pad)];
        float scale = width / weights.Sum(), at = 0f;
        ImDrawListPtr draw = ImGui.GetWindowDrawList();
        bool changed = false;
        for (int i = 0; i < options.Length; i++)
        {
            float each = weights[i] * scale;
            Vector2 min = origin + new Vector2(at, 0), max = min + new Vector2(each, height);
            at += each;
            ImGui.SetCursorScreenPos(min);
            if (ImGui.InvisibleButton(options[i], new Vector2(each, height)) && selected != i)
            {
                selected = i;
                changed = true;
            }

            bool on = selected == i, hot = ImGui.IsItemHovered();
            if (hot && tips is not null && i < tips.Length) ImGui.SetTooltip(tips[i]);
            ImDrawFlags corners = i == 0 ? ImDrawFlags.RoundCornersLeft : i == options.Length - 1 ? ImDrawFlags.RoundCornersRight : ImDrawFlags.RoundCornersNone;
            draw.AddRectFilled(min, max, ImGui.GetColorU32(on ? Theme.Accent : hot ? Theme.ButtonHover : Theme.Button), Theme.WidgetRounding, corners);
            if (i > 0) draw.AddLine(min, new Vector2(min.X, max.Y), ImGui.GetColorU32(Theme.Outline));
            string shown = Elide(options[i], each - 1f);
            Vector2 text = ImGui.CalcTextSize(shown);
            draw.AddText(min + (new Vector2(each, height) - text) / 2f, ImGui.GetColorU32(on ? Theme.TextBright : Theme.Text), shown);
        }

        // Lets a caller continue the line with SameLine.
        ImGui.SetCursorScreenPos(new Vector2(origin.X + width, origin.Y));
        ImGui.Dummy(new Vector2(0, height));
        return changed;
    }

    private static void Fill() => ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - RightInset);

    // Leaves the cursor at the control.
    internal static void Row(string label, float column = Theme.LabelWidth)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        string shown = Elide(label, column - 12f);
        ImGui.TextUnformatted(shown);
        ImGui.PopStyleColor();
        if (shown != label && ImGui.IsItemHovered()) ImGui.SetTooltip(label);
        ImGui.SameLine(column);
    }

    // Cuts from the right with dots to fit.
    public static string Elide(string text, float room)
    {
        if (ImGui.CalcTextSize(text).X <= room) return text;
        int length = text.Length;
        while (length > 1 && ImGui.CalcTextSize(text[..length] + "...").X > room) length--;
        return text[..length].TrimEnd() + "...";
    }
}
