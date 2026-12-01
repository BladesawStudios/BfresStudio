namespace BfresStudio;

/// <summary>The lighting and scene controls of the Shaded render mode, which the General tab edits and the game renderer reads.</summary>
/// <remarks>
/// Every setter clamps to the range its slider offers and raises <see cref="Changed"/> and bumps <see cref="Version"/> when the value really changes, so the renderer can tell with one
/// number that its picture is out of date. The defaults are what the mode starts with; <see cref="Reset"/> returns to them.
/// </remarks>
public sealed class ShadedSettings
{
    public const float DefaultSunStrength = 2.5f, DefaultKeyLight = 6f, DefaultExposure = 0.34f, DefaultOcclusion = 1f, DefaultSubsurface = 0.5f, DefaultFogDensity = 1f, DefaultSunAzimuth = 0f, DefaultSunElevation = 50f, DefaultReflections = 0.3f;

    private float _sunStrength = DefaultSunStrength, _keyLight = DefaultKeyLight, _exposure = DefaultExposure, _sunAzimuth = DefaultSunAzimuth, _sunElevation = DefaultSunElevation, _reflections = DefaultReflections, _wetness, _fogDensity = DefaultFogDensity, _occlusion = DefaultOcclusion, _subsurface = DefaultSubsurface;

    public event Action? Changed;

    // Counts changes.
    public int Version { get; private set; }

    // 1 is the game's level.
    public float SunStrength { get => _sunStrength; set => Set(ref _sunStrength, Math.Clamp(value, 0f, 8f)); }

    // The two front lights that give eyes their catchlights.
    public float KeyLight { get => _keyLight; set => Set(ref _keyLight, Math.Clamp(value, 0f, 20f)); }

    // Degrees: 0 is in front (+Z), 90 toward +X.
    public float SunAzimuth { get => _sunAzimuth; set => Set(ref _sunAzimuth, Math.Clamp(value, -180f, 180f)); }

    // Degrees: 0 is the horizon, 90 overhead.
    public float SunElevation { get => _sunElevation; set => Set(ref _sunElevation, Math.Clamp(value, 0f, 90f)); }

    // 0 to 1. Low keeps skin from glinting.
    public float Reflections { get => _reflections; set => Set(ref _reflections, Math.Clamp(value, 0f, 2f)); }

    public float Exposure { get => _exposure; set => Set(ref _exposure, Math.Clamp(value, 0.02f, 1f)); }

    // 0 dry, 1 soaked.
    public float Wetness { get => _wetness; set => Set(ref _wetness, Math.Clamp(value, 0f, 1f)); }

    // Relative to the place's own; 0 is off.
    public float FogDensity { get => _fogDensity; set => Set(ref _fogDensity, Math.Clamp(value, 0f, 4f)); }

    // 0 is off.
    public float Occlusion { get => _occlusion; set => Set(ref _occlusion, Math.Clamp(value, 0f, 2f)); }

    // 0 is off.
    public float Subsurface { get => _subsurface; set => Set(ref _subsurface, Math.Clamp(value, 0f, 1f)); }

    public void Reset()
    {
        SunStrength = DefaultSunStrength;
        SunAzimuth = DefaultSunAzimuth;
        SunElevation = DefaultSunElevation;
        Reflections = DefaultReflections;
        KeyLight = DefaultKeyLight;
        Exposure = DefaultExposure;
        Wetness = 0f;
        FogDensity = DefaultFogDensity;
        Occlusion = DefaultOcclusion;
        Subsurface = DefaultSubsurface;
    }

    private void Set(ref float field, float value)
    {
        if (field == value) return;
        field = value;
        Version++;
        Changed?.Invoke();
    }
}
