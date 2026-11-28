namespace BfresStudio;

/// <summary>Reads a material the way its game does, for the games the textured view knows.</summary>
/// <remarks>Each game's reading is in a folder of its own. A game or a shader without one gives null, and the view then draws the material's albedo alone.</remarks>
public static class GameSurfaces
{
    public static Surface? Read(TextureGame? game, MaterialData material) => game switch
    {
        TextureGame.Totk => TotkSurface.Read(material),
        TextureGame.Oot => OotSurface.Read(material),
        _ => null,
    };
}
