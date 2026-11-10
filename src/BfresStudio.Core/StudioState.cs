namespace BfresStudio;

/// <summary>Everything the panels show and edit: the viewport camera and what the viewport draws.</summary>
/// <remarks>Panels hold no state of their own beyond what is on screen. The state is created once by the app and passed to every panel.</remarks>
public sealed class StudioState
{
    public OrbitCamera Camera { get; } = new();

    public ViewportSettings Viewport { get; } = new();
}
