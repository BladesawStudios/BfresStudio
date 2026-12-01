using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>Wraps a row of controls and sizes a control to the room there is.</summary>
/// <remarks>It keeps controls from running off the edge of a narrow panel.</remarks>
public static class Flow
{
    public static float ButtonWidth(string label) => ImGui.CalcTextSize(label, true).X + ImGui.GetStyle().FramePadding.X * 2f;

    // Call instead of SameLine, before the item: wraps when width doesn't fit.
    public static void Next(float width)
    {
        float right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        if (ImGui.GetItemRectMax().X + ImGui.GetStyle().ItemSpacing.X + width <= right) ImGui.SameLine();
    }

    public static bool Button(string label, bool first = false)
    {
        if (!first) Next(ButtonWidth(label));
        return ImGui.Button(label);
    }

    // want, limited to the room left but at least least.
    public static float Fit(float want, float least = 60f) => MathF.Max(least, MathF.Min(want, ImGui.GetContentRegionAvail().X));
}
