namespace BfresStudio;

/// <summary>How the viewport draws: the render mode of the model, the floor grid and the axis lines on it.</summary>
/// <remarks>Plain switches the viewport panel edits and the renderer reads each frame.</remarks>
public sealed class ViewportSettings
{
    public RenderMode Mode { get; set; } = RenderMode.Textured;

    public bool ShowGrid { get; set; } = true;

    public bool ShowAxes { get; set; } = true;

    public bool ShowSkeleton { get; set; } = false;

    // Null for the default gradient.
    public System.Numerics.Vector3? Background { get; set; }
}
