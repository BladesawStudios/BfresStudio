namespace BfresStudio;

/// <summary>What the pointer looks like over the interface.</summary>
/// <remarks>The interface says which each frame through <see cref="HostWindow"/>, and the app shows it.</remarks>
public enum PointerShape
{
    Arrow,
    Text,
    Hand,
    Move,
    ResizeAcross,
    ResizeUpDown,
    ResizeRisingDiagonal,
    ResizeFallingDiagonal,
    NotAllowed,
}
