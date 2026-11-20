using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Lays a row of controls out so that it wraps instead of running off the edge of a narrow panel, and sizes a control to the room there is.</summary>
public static class Flow
{
    /// <summary>The width a button with this label takes.</summary>
    public static float ButtonWidth(string label) => ImGui.CalcTextSize(label, true).X + ImGui.GetStyle().FramePadding.X * 2f;

    /// <summary>Puts the next item (<paramref name="width"/> wide) beside the one just drawn when it fits in the room left on the line, and otherwise leaves it to start a new line. Call it before the item, in place of SameLine.</summary>
    public static void Next(float width)
    {
        float right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        if (ImGui.GetItemRectMax().X + ImGui.GetStyle().ItemSpacing.X + width <= right) ImGui.SameLine();
    }

    /// <summary>A button that wraps to a new line when it does not fit beside the one before it.</summary>
    public static bool Button(string label, bool first = false)
    {
        if (!first) Next(ButtonWidth(label));
        return ImGui.Button(label);
    }

    /// <summary>The width to give a control that would like <paramref name="want"/> pixels: no more than the room left on the line, and not so little that it cannot be used.</summary>
    public static float Fit(float want, float least = 60f) => MathF.Max(least, MathF.Min(want, ImGui.GetContentRegionAvail().X));

    /// <summary>A window size that fits the display with a margin to spare.</summary>
    public static float Window(float want, float display, float margin = 40f) => MathF.Max(240f, MathF.Min(want, display - margin));
}
