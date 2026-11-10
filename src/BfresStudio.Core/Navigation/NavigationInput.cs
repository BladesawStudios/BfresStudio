using System.Numerics;

namespace BfresStudio;

[Flags]
public enum MouseButtons
{
    None = 0,
    Left = 1,
    Middle = 2,
    Right = 4,
}

[Flags]
public enum KeyModifiers
{
    None = 0,
    Shift = 1,
    Ctrl = 2,
    Alt = 4,
}

/// <summary>One frame of the pointer's state over the viewport, as a navigation style sees it.</summary>
/// <remarks>
/// <see cref="Dragging"/> is true while a drag that started on the viewport is going on, wherever the pointer is now; <see cref="Hovered"/> is true while the pointer is over it. <see cref="Fly"/> holds the
/// movement keys as an axis each (X right, Y up, Z forward, each -1 to 1) and is zero unless the style asked for them. It carries no ImGui types so the styles can be tested.
/// </remarks>
public readonly record struct NavigationInput(Vector2 Delta, float Wheel, MouseButtons Buttons, KeyModifiers Modifiers, Vector3 Fly, float ViewportHeight, float DeltaTime, bool Hovered, bool Dragging)
{
    public bool Has(MouseButtons button) => (Buttons & button) != 0;

    public bool Has(KeyModifiers modifier) => (Modifiers & modifier) != 0;
}
