using System.Numerics;

namespace BfresStudio;

/// <summary>The colours the viewport is drawn on.</summary>
/// <remarks>The default is a gradient from <see cref="Top"/> to <see cref="Bottom"/>; a colour the user picks fills it flat. <see cref="Default"/> is the colour shown before one is picked.</remarks>
public static class BackgroundColors
{
    public static readonly Vector3 Top = new(0.165f, 0.165f, 0.173f), Bottom = new(0.098f, 0.098f, 0.102f);

    public static Vector3 Default => Vector3.Lerp(Bottom, Top, 0.5f);
}
