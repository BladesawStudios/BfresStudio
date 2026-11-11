using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Labelled property rows in the layout of Blender's properties editor: the label on the left in a dim colour and the control filling the rest of the row.</summary>
/// <remarks>Each row pushes the label as its ID scope, so two panels may use the same label. The controls are flat fields with the theme's rounding; <see cref="Segmented"/> draws a row of joined options.</remarks>
public static class Props
{
    private const float RightInset = 8f;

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
        Fill();
        bool changed = ImGui.SliderFloat("##value", ref value, min, max, format);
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
        ImGui.TextUnformatted(text);
    }

    // A value that may be wider than the row: it is cut from the left with dots (the end of a path or name is the part that matters) and shows in full as a tooltip.
    public static void Clipped(string label, string text)
    {
        Row(label);
        string shown = Fit(text, ImGui.GetContentRegionAvail().X - RightInset);
        ImGui.TextUnformatted(shown);
        if (shown != text && ImGui.IsItemHovered()) ImGui.SetTooltip(text);
    }

    /// <summary>The text cut from the left with dots until it fits the width; unchanged when it already does.</summary>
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
        Vector2 origin = ImGui.GetCursorScreenPos();
        float width = ImGui.GetContentRegionAvail().X - RightInset, height = ImGui.GetFrameHeight();
        // Each segment is as wide as its label plus padding, scaled so the row fills the field.
        float[] weights = [.. options.ToArray().Select(o => ImGui.CalcTextSize(o).X + 26f)];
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
            ImDrawFlags corners = i == 0 ? ImDrawFlags.RoundCornersLeft : i == options.Length - 1 ? ImDrawFlags.RoundCornersRight : ImDrawFlags.RoundCornersNone;
            draw.AddRectFilled(min, max, ImGui.GetColorU32(on ? Theme.Accent : hot ? Theme.ButtonHover : Theme.Button), Theme.WidgetRounding, corners);
            if (i > 0) draw.AddLine(min, new Vector2(min.X, max.Y), ImGui.GetColorU32(Theme.Outline));
            Vector2 text = ImGui.CalcTextSize(options[i]);
            draw.AddText(min + (new Vector2(each, height) - text) / 2f, ImGui.GetColorU32(on ? Theme.TextBright : Theme.Text), options[i]);
        }

        ImGui.SetCursorScreenPos(new Vector2(origin.X, origin.Y + height));
        ImGui.Dummy(Vector2.Zero);
        ImGui.PopID();
        return changed;
    }

    private static void Fill() => ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - RightInset);

    private static void Row(string label)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.TextDim);
        ImGui.TextUnformatted(label);
        ImGui.PopStyleColor();
        ImGui.SameLine(Theme.LabelWidth);
    }
}
