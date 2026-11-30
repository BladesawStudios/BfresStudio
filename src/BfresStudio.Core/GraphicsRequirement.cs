namespace BfresStudio;

/// <summary>The graphics the studio asks of a computer, and what the user is told when they are not there.</summary>
/// <remarks>One definition for the window's context, the message shown when it cannot be made and the notice shown when the decompiled view fails.</remarks>
public static class GraphicsRequirement
{
    public const int Major = 4, Minor = 5;

    public static string Name => $"OpenGL {Major}.{Minor}";

    public static string StartupTitle => "BfresStudio could not start";

    public static string StartupMessage(string reason) =>
        $"BfresStudio and its decompiled game shaders require {Name}, and a window using it could not be opened.\n\n"
        + $"Update the graphics driver, or use a graphics card that supports {Name}.\n\n{reason}";
}
