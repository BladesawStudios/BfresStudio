namespace BfresStudio;

/// <summary>Blender's viewport controls: middle mouse (or the right button, for a mouse or pad without a middle one) orbits, with Shift pans and with Ctrl zooms; Alt with the left button orbits for a mouse without a middle button; the wheel zooms.</summary>
public sealed class BlenderNavigation : INavigationStyle
{
    private const float OrbitPerPixel = 0.0065f, ZoomPerPixel = 0.045f;

    public bool WantsFlyKeys(NavigationInput input) => false;

    public void Apply(OrbitCamera camera, NavigationInput input, StudioSettings settings)
    {
        float direction = settings.InvertZoom ? -1f : 1f;
        if (input.Hovered && input.Wheel != 0f) camera.ZoomSmooth(input.Wheel * settings.ZoomSpeed * direction);
        if (!input.Dragging) return;
        bool middle = input.Has(MouseButtons.Middle) || input.Has(MouseButtons.Right), altLeft = input.Has(KeyModifiers.Alt) && input.Has(MouseButtons.Left);
        if (!middle && !altLeft) return;
        if (input.Has(KeyModifiers.Ctrl)) camera.Zoom(-input.Delta.Y * ZoomPerPixel * settings.ZoomSpeed * direction);
        else if (input.Has(KeyModifiers.Shift)) camera.Pan(input.Delta.X, input.Delta.Y, input.ViewportHeight);
        else camera.Orbit(-input.Delta.X * OrbitPerPixel * settings.OrbitSensitivity, input.Delta.Y * OrbitPerPixel * settings.OrbitSensitivity);
    }
}
