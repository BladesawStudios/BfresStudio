namespace BfresStudio;

/// <summary>How the viewport draws: the render mode of the model, the floor grid and the axis lines on it.</summary>
/// <remarks>Plain switches the viewport panel edits and the renderer reads each frame.</remarks>
public sealed class ViewportSettings
{
    public RenderMode Mode { get; set; } = RenderMode.Textured;

    public bool ShowGrid { get; set; } = true;

    public bool ShowAxes { get; set; } = true;

    /// <summary>Draws the skeleton's bones as a wireframe over the model.</summary>
    public bool ShowSkeleton { get; set; } = false;
}
