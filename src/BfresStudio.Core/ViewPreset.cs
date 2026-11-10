namespace BfresStudio;

/// <summary>The six axis-aligned views a camera can snap to, named for the side of the model they look at.</summary>
/// <remarks>Front looks down the negative Z axis from +Z, where the games' models face. Y is up, as in the model files.</remarks>
public enum ViewPreset
{
    Front,
    Back,
    Right,
    Left,
    Top,
    Bottom,
}
