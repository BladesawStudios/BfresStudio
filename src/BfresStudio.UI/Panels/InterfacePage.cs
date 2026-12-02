using System.Numerics;
using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Interface page of the preferences: how big the interface is, what the viewport is drawn on and what opens when the studio starts.</summary>
/// <remarks>Every change applies at once. The scale is a choice of the usual sizes or Auto, which follows the screen the window is on, and a window too small for the scale chosen draws smaller than asked.</remarks>
internal static class InterfacePage
{
    private static readonly float[] Scales = [0f, 0.75f, 1f, 1.25f, 1.5f, 2f, 2.5f];
    private static readonly string[] Names = ["Auto", "75%", "100%", "125%", "150%", "200%", "250%"];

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
        int chosen = Math.Max(Array.FindIndex(Scales, s => MathF.Abs(s - settings.GuiScale) < 0.001f), 0);
        if (Props.Segmented("GUI Scale", ref chosen, Names)) settings.GuiScale = Scales[chosen];
        float text = settings.TextSize;
        if (Props.Slider("Text Size", ref text, 11f, 22f, "%.0f")) settings.TextSize = MathF.Round(text);
        float shown = state.Window.GuiScale;
        string note = settings.GuiScale <= 0f ? $"Auto is {shown:P0} on this screen." : "";
        if (settings.GuiScale > 0f && MathF.Abs(shown - settings.GuiScale) > 0.01f) note = $"The window is too small for that, so it is drawn at {shown:P0}.";
        if (note.Length > 0) Note.Draw(note);
        Note.Draw("If the interface ever gets out of hand, Ctrl + 0 puts the scale back to Auto.");
    }

    private static void Viewport(StudioSettings settings)
    {
        using Section section = Section.Begin("Viewport");
        if (!section.Open) return;
        Props.Row("Background");
        Vector3 color = settings.ViewportBackground ?? BackgroundColors.Default;
        ImGui.SetNextItemWidth(Math.Max(ImGui.GetContentRegionAvail().X - 90f, 60f));
        if (ImGui.ColorEdit3("##background", ref color, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel)) settings.ViewportBackground = color;
        ImGui.SameLine();
        ImGui.BeginDisabled(settings.ViewportBackground is null);
        if (ImGui.Button("Reset")) settings.ViewportBackground = null;
        ImGui.EndDisabled();
        if (settings.ViewportBackground is null) Note.Draw("The default is a soft grey gradient.");
    }

    private static void Startup(StudioSettings settings)
    {
        using Section section = Section.Begin("Startup");
        if (!section.Open) return;
        bool reopen = settings.ReopenLast;
        if (Props.Check("Open Last Files", ref reopen)) settings.ReopenLast = reopen;
        Note.Draw("Opens again the files that were open when the studio last closed.");
    }
}
