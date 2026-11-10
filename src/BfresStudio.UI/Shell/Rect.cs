using System.Numerics;

namespace BfresStudio.UI;

/// <summary>A rectangle in window pixels.</summary>
/// <remarks>Used by the shell to place areas; <see cref="Max"/> is the exclusive bottom-right corner.</remarks>
public readonly record struct Rect(float X, float Y, float Width, float Height)
{
    public Vector2 Min => new(X, Y);

    public Vector2 Max => new(X + Width, Y + Height);

    public Vector2 Size => new(Width, Height);

    public bool Contains(Vector2 point) => point.X >= X && point.Y >= Y && point.X < X + Width && point.Y < Y + Height;
}
