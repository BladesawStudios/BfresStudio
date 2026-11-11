using System.Numerics;

namespace BfresStudio;

/// <summary>Unity's scene view controls: Alt with the left button orbits, Alt with the right button zooms, middle mouse pans, the wheel zooms, and holding the right button turns the camera in place, as a first-person view does, and flies with the movement keys.</summary>
/// <remarks>Flying moves the camera at a speed proportional to its distance from the target, so a large model and a small one both feel the same; Shift doubles it.</remarks>
public sealed class UnityNavigation : INavigationStyle
{
    private const float OrbitPerPixel = 0.0065f, ZoomPerPixel = 0.045f, FlyUnitsPerSecond = 0.9f;

    public bool WantsFlyKeys(NavigationInput input) => input.Dragging && input.Has(MouseButtons.Right) && !input.Has(KeyModifiers.Alt);

    public void Apply(OrbitCamera camera, NavigationInput input, StudioSettings settings)
    {
        float direction = settings.InvertZoom ? -1f : 1f;
        // With the right button held the wheel sets how fast the camera flies, as in Unity; otherwise it zooms.
        if (input.Wheel != 0f && input.Dragging && input.Has(MouseButtons.Right) && !input.Has(KeyModifiers.Alt)) settings.FlySpeed *= MathF.Pow(1.2f, input.Wheel);
        else if (input.Hovered && input.Wheel != 0f) camera.ZoomSmooth(input.Wheel * settings.ZoomSpeed * direction);
        if (!input.Dragging) return;
        bool alt = input.Has(KeyModifiers.Alt);
        if (input.Has(MouseButtons.Middle)) camera.Pan(input.Delta.X, input.Delta.Y, input.ViewportHeight);
        else if (alt && input.Has(MouseButtons.Left)) camera.Orbit(-input.Delta.X * OrbitPerPixel * settings.OrbitSensitivity, input.Delta.Y * OrbitPerPixel * settings.OrbitSensitivity);
        else if (alt && input.Has(MouseButtons.Right)) camera.Zoom((input.Delta.X - input.Delta.Y) * ZoomPerPixel * settings.ZoomSpeed * direction);
        else if (input.Has(MouseButtons.Right)) Fly(camera, input, settings);
    }

    private static void Fly(OrbitCamera camera, NavigationInput input, StudioSettings settings)
    {
        camera.Look(-input.Delta.X * OrbitPerPixel * settings.OrbitSensitivity, input.Delta.Y * OrbitPerPixel * settings.OrbitSensitivity);
        if (input.Fly == Vector3.Zero) return;
        float speed = FlyUnitsPerSecond * settings.FlySpeed * camera.Distance * (input.Has(KeyModifiers.Shift) ? 2f : 1f) * input.DeltaTime;
        camera.Fly(input.Fly * speed);
    }
}
