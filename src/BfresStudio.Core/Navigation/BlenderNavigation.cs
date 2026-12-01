namespace BfresStudio;

/// <summary>Blender's viewport controls.</summary>
/// <remarks>The middle or right button orbits, with Shift panning and Ctrl zooming. Alt with the left button does the same, and the wheel zooms.</remarks>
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
