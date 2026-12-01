namespace BfresStudio;

/// <summary>How an exported texture is written.</summary>
public enum ImageFileKind
{
    // As the game reads it: channel sources applied, a normal map's blue rebuilt.
    Png,

    // The stored channels, which is what to edit and import again.
    PngStored,

    // Every mip in the stored format.
    Dds,
}
