using ImGuiNET;

namespace BfresStudio.UI;

/// <summary>The Navigation page of the preferences: how the viewport's camera is driven.</summary>
/// <remarks>The style and its speeds come first, then what each key and button does in that style.</remarks>
internal static class NavigationPage
{
    public static void Draw(StudioSettings settings)
    {
        Style(settings);
        Controls(settings);
    }

    private static void Style(StudioSettings settings)
    {
        using Section section = Section.Begin("Viewport Controls");
        if (!section.Open) return;
        int style = (int)settings.Navigation;
        if (Props.Segmented("Style", ref style, ["Blender", "Unity"])) settings.Navigation = (NavigationStyle)style;
        float orbit = settings.OrbitSensitivity, zoom = settings.ZoomSpeed, fly = settings.FlySpeed;
        bool invert = settings.InvertZoom;
        if (Props.Slider("Orbit Sensitivity", ref orbit, 0.2f, 3f, "%.2f")) settings.OrbitSensitivity = orbit;
        if (Props.Slider("Zoom Speed", ref zoom, 0.2f, 3f, "%.2f")) settings.ZoomSpeed = zoom;
        if (settings.Navigation == NavigationStyle.Unity && Props.Slider("Fly Speed", ref fly, 0.1f, 5f, "%.2f")) settings.FlySpeed = fly;
        if (Props.Check("Invert Zoom", ref invert)) settings.InvertZoom = invert;
    }

    private static void Controls(StudioSettings settings)
    {
        using Section section = Section.Begin($"{settings.Navigation} Controls");
        if (!section.Open) return;
        foreach (NavigationBinding binding in NavigationBindings.For(settings.Navigation))
        {
            ImGui.AlignTextToFramePadding();
            GeneralPage.Dim(binding.Action);
            // Measured from where the section's rows start, which SameLine counts for itself.
            ImGui.SameLine(Theme.BindingColumn);
            ImGui.TextUnformatted(binding.Input);
        }
    }
}
