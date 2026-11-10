namespace BfresStudio;

/// <summary>Looks up the navigation style object for a <see cref="NavigationStyle"/>.</summary>
/// <remarks>The style objects hold no state, so one instance of each is shared.</remarks>
public static class NavigationStyles
{
    private static readonly BlenderNavigation Blender = new();
    private static readonly UnityNavigation Unity = new();

    public static INavigationStyle For(NavigationStyle style) => style == NavigationStyle.Unity ? Unity : Blender;
}
