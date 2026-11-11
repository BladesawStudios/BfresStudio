namespace BfresStudio;

/// <summary>The lighting and scene controls of the Shaded render mode, which the General tab edits and the game renderer reads.</summary>
/// <remarks>
/// Every setter clamps to the range its slider offers and raises <see cref="Changed"/> and bumps <see cref="Version"/> when the value really changes, so the renderer can tell with one
/// number that its picture is out of date. The defaults are what the mode starts with; <see cref="Reset"/> returns to them.
/// </remarks>
public sealed class ShadedSettings
{
    public const float DefaultSunStrength = 2.5f, DefaultKeyLight = 6f, DefaultExposure = 0.18f, DefaultOcclusion = 1f, DefaultSubsurface = 0.5f, DefaultFogDensity = 1f;

    private float _sunStrength = DefaultSunStrength, _keyLight = DefaultKeyLight, _exposure = DefaultExposure, _wetness, _fogDensity = DefaultFogDensity, _occlusion = DefaultOcclusion, _subsurface = DefaultSubsurface;

    public event Action? Changed;

    /// <summary>Counts every change, so a consumer can compare it with the number it last saw.</summary>
    public int Version { get; private set; }

    /// <summary>How strong the sun and the character light rig built from it are; 1 is the game's own level.</summary>
    public float SunStrength { get => _sunStrength; set => Set(ref _sunStrength, Math.Clamp(value, 0f, 8f)); }

    /// <summary>The power of the two lights placed in front of the model at the camera's side, which give the eyes their catchlights.</summary>
    public float KeyLight { get => _keyLight; set => Set(ref _keyLight, Math.Clamp(value, 0f, 20f)); }

    public float Exposure { get => _exposure; set => Set(ref _exposure, Math.Clamp(value, 0.02f, 1f)); }

    /// <summary>How wet the model looks, from 0 (dry) to 1.</summary>
    public float Wetness { get => _wetness; set => Set(ref _wetness, Math.Clamp(value, 0f, 1f)); }

    /// <summary>How thick the distance fog is relative to the place's own; 0 turns it off.</summary>
    public float FogDensity { get => _fogDensity; set => Set(ref _fogDensity, Math.Clamp(value, 0f, 4f)); }

    /// <summary>How dark ambient occlusion makes creases; 0 turns it off.</summary>
    public float Occlusion { get => _occlusion; set => Set(ref _occlusion, Math.Clamp(value, 0f, 2f)); }

    /// <summary>How much light skin scatters; 0 turns it off.</summary>
    public float Subsurface { get => _subsurface; set => Set(ref _subsurface, Math.Clamp(value, 0f, 1f)); }

    public void Reset()
    {
        SunStrength = DefaultSunStrength;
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
