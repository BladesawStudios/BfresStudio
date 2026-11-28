namespace BfresStudio;

/// <summary>How the viewport draws the model.</summary>
/// <remarks>Wireframe draws the triangle edges only. Clay is grey and lit, ignoring materials. Textured, which the interface calls Approximated, approximates each material from its textures, by a shader that imitates the game's where there is one. Shaded, called Decompiled, draws with the game's own shaders through the game renderer, and needs the user's game files.</remarks>
public enum RenderMode
{
    Wireframe,
    Clay,
    Textured,
    Shaded,
}
