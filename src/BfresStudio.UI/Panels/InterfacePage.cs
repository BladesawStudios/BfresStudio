using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Interface page of the preferences: how big the interface is, what the viewport is drawn on and what opens when the studio starts.</summary>
/// <remarks>Every change applies at once. The scale is a choice of the usual sizes or Auto, which follows the screen the window is on.</remarks>
internal static class InterfacePage
{
    private static readonly float[] Scales = [0.75f, 1f, 1.25f, 1.5f, 1.75f, 2f, 2.5f, 3f];

    public static void Draw(StudioState state)
    {
        Size(state);
        Viewport(state.Settings);
        Startup(state.Settings);
    }

    private static void Size(StudioState state)
    {
        using Section section = Section.Begin("Size");
        if (!section.Open) return;
        StudioSettings settings = state.Settings;
        ImGui.AlignTextToFramePadding();
        GeneralPage.Dim("GUI Scale");
        ImGui.SameLine(Theme.BindingColumn);
        ImGui.SetNextItemWidth(Theme.ShortFieldWidth);
        string shown = settings.GuiScale <= 0f ? $"Auto ({state.Window.GuiScale:P0})" : settings.GuiScale.ToString("P0");
        if (ImGui.BeginCombo("##guiScale", shown))
        {
            if (ImGui.Selectable("Auto", settings.GuiScale <= 0f)) settings.GuiScale = 0f;
            foreach (float scale in Scales)
                if (ImGui.Selectable(scale.ToString("P0"), MathF.Abs(settings.GuiScale - scale) < 0.001f)) settings.GuiScale = scale;
            ImGui.EndCombo();
        }

        if (ImGui.IsItemHovered()) Tooltip.Show("Makes the whole interface bigger or smaller. Auto follows your screen's own scale setting.");
        float text = settings.TextSize;
        if (Props.Slider("Text Size", ref text, 11f, 22f, "%.0f")) settings.TextSize = MathF.Round(text);
        if (ImGui.IsItemHovered()) Tooltip.Show("Very large text can overflow the panels. Raise the GUI scale first.");
    }

    private static void Viewport(StudioSettings settings)
    {
        using Section section = Section.Begin("Viewport");
        if (!section.Open) return;
        ImGui.AlignTextToFramePadding();
        GeneralPage.Dim("Background");
        ImGui.SameLine(Theme.BindingColumn);
        Vector3 color = settings.ViewportBackground ?? BackgroundColors.Default;
        if (ImGui.ColorEdit3("##background", ref color, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel)) settings.ViewportBackground = color;
        ImGui.SameLine();
        ImGui.BeginDisabled(settings.ViewportBackground is null);
        if (ImGui.SmallButton("Reset")) settings.ViewportBackground = null;
        ImGui.EndDisabled();
    }

    private static void Startup(StudioSettings settings)
    {
        using Section section = Section.Begin("Startup");
        if (!section.Open) return;
        bool reopen = settings.ReopenLast;
        if (ImGui.Checkbox("Open the files from last time", ref reopen)) settings.ReopenLast = reopen;
        if (ImGui.IsItemHovered()) Tooltip.Show("Opens again whatever was open when you last closed the studio.");
    }
}
