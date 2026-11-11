namespace BfresStudio;

/// <summary>How the viewport draws the model.</summary>
/// <remarks>Wireframe draws the triangle edges only. Clay is grey and lit, ignoring materials. Textured approximates each material by its albedo texture under simple lighting. Shaded draws with the game's own shaders through the game renderer, and needs the user's game files.</remarks>
public enum RenderMode
{
    Wireframe,
    Clay,
    Textured,
    Shaded,
}
