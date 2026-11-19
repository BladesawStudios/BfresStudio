namespace BfresStudio;

/// <summary>The games whose own shaders can draw the Shaded render mode, by the renderer that does it.</summary>
/// <remarks>Unknown is a folder that is none of them. The values name the game's dump layout, not a console: a dump says which renderer reads it.</remarks>
public enum ShadedGame
{
    Unknown,
    Oot,
    Totk,
    Botw,
}
