namespace BfresStudio;

/// <summary>Where the studio's window was left: its top left corner and size in pixels, and whether it was maximised.</summary>
/// <remarks>The corner and size are those of the window before it was maximised, so leaving maximised brings back what it was.</remarks>
public sealed record WindowPlacement(int X, int Y, int Width, int Height, bool Maximized);
