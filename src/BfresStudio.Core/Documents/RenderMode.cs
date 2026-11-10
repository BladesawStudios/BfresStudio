namespace BfresStudio;

/// <summary>How the viewport draws the model.</summary>
/// <remarks>Wireframe draws the triangle edges only. Clay is grey and lit, ignoring materials. Textured approximates each material by its albedo texture under simple lighting.</remarks>
public enum RenderMode
{
    Wireframe,
    Clay,
    Textured,
}
