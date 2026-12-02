namespace BfresStudio;

/// <summary>What a material's render state does with the surface, as the Add Material window can ask for it.</summary>
/// <remarks>Read from the material's render info, so it is the same for every game: Translucent blends over what is behind, Additive adds to it, and Cutout drops the pixels the alpha test fails.</remarks>
[Flags]
public enum MaterialTraits
{
    None = 0,
    Translucent = 1,
    Additive = 2,
    Cutout = 4,
}
