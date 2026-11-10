namespace BfresStudio;

/// <summary>The user's preferences: how the viewport is navigated and how sensitive it is.</summary>
/// <remarks>Every setter raises <see cref="Changed"/> when the value actually changes, which the app uses to save them. Values are clamped to the ranges the preferences window offers.</remarks>
public sealed class StudioSettings
{
    private NavigationStyle _navigation;
    private float _orbitSensitivity = 1f, _zoomSpeed = 1f, _flySpeed = 1f;
    private bool _invertZoom;

    public event Action? Changed;

    public NavigationStyle Navigation
    {
        get => _navigation;
        set => Set(ref _navigation, value);
    }

    public float OrbitSensitivity
    {
        get => _orbitSensitivity;
        set => Set(ref _orbitSensitivity, Math.Clamp(value, 0.2f, 3f));
    }

    public float ZoomSpeed
    {
        get => _zoomSpeed;
        set => Set(ref _zoomSpeed, Math.Clamp(value, 0.2f, 3f));
    }

    public float FlySpeed
    {
        get => _flySpeed;
        set => Set(ref _flySpeed, Math.Clamp(value, 0.1f, 5f));
    }

    public bool InvertZoom
    {
        get => _invertZoom;
        set => Set(ref _invertZoom, value);
    }

    private void Set<T>(ref T field, T value) where T : struct
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed?.Invoke();
    }
}
