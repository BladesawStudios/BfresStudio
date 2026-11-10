namespace BfresStudio;

/// <summary>Moves the camera from the pointer's state the way one program's viewport does.</summary>
/// <remarks><see cref="WantsFlyKeys"/> says whether the style reads the movement keys, so the UI polls them only when needed.</remarks>
public interface INavigationStyle
{
    bool WantsFlyKeys(NavigationInput input);

    void Apply(OrbitCamera camera, NavigationInput input, StudioSettings settings);
}
