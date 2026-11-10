namespace BfresStudio;

/// <summary>One line of a navigation style's controls: what it does and how it is done.</summary>
public readonly record struct NavigationBinding(string Action, string Input);

/// <summary>The controls of each navigation style as text, for the preferences window and the status bar.</summary>
/// <remarks>The lists describe what the styles in this folder do; the style tests check the same inputs, so the two stay together.</remarks>
public static class NavigationBindings
{
    private static readonly NavigationBinding[] Blender =
    [
        new("Orbit", "Middle Mouse"),
        new("Pan", "Shift + Middle Mouse"),
        new("Zoom", "Wheel, or Ctrl + Middle Mouse"),
        new("Orbit without a middle button", "Alt + Left Mouse"),
        new("Front / Right / Top", "Numpad 1 / 3 / 7"),
        new("Opposite side", "Ctrl + Numpad"),
        new("Perspective / Orthographic", "Numpad 5"),
        new("Frame the model", "F"),
        new("Reset the view", "Home"),
    ];

    private static readonly NavigationBinding[] Unity =
    [
        new("Orbit", "Alt + Left Mouse"),
        new("Pan", "Middle Mouse"),
        new("Zoom", "Wheel, or Alt + Right Mouse"),
        new("Look around", "Right Mouse"),
        new("Fly", "Right Mouse + W A S D Q E, Shift for speed"),
        new("Front / Right / Top", "Numpad 1 / 3 / 7"),
        new("Perspective / Orthographic", "Numpad 5"),
        new("Frame the model", "F"),
        new("Reset the view", "Home"),
    ];

    public static IReadOnlyList<NavigationBinding> For(NavigationStyle style) => style == NavigationStyle.Unity ? Unity : Blender;

    /// <summary>The few controls the status bar shows: the first lines of the list that matter most.</summary>
    public static string Hint(NavigationStyle style) => string.Join("      ", For(style).Take(style == NavigationStyle.Unity ? 5 : 3).Select(b => $"{b.Input}  {b.Action}"));
}
