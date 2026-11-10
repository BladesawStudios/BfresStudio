namespace BfresStudio;

/// <summary>What the viewport draws besides the model: the floor grid and the axis lines on it.</summary>
/// <remarks>Plain switches the viewport panel edits and the renderer reads each frame.</remarks>
public sealed class ViewportSettings
{
    public bool ShowGrid { get; set; } = true;

    public bool ShowAxes { get; set; } = true;
}
