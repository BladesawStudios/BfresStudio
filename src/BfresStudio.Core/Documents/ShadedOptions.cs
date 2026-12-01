namespace BfresStudio;

/// <summary>The viewport and preview settings that the game renderer drawing the open model acts on.</summary>
/// <remarks>A control for one that is not among them is not shown.</remarks>
[Flags]
public enum ShadedOptions
{
    None = 0,
    Supersampling = 1,

    // A smaller picture while the camera moves.
    FastPreview = 2,
    FieldHaze = 4,

    // The studio's own sun, exposure, weather and surface sliders.
    Lighting = 8,

    // Material previews on a sphere in place of the shapes.
    SpherePreview = 16,
}
