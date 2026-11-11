namespace BfresStudio;

/// <summary>How an exported texture is written.</summary>
public enum ImageFileKind
{
    /// <summary>A PNG of the texture as the game reads it: its channel sources applied and, for a two-channel normal map, the blue channel rebuilt.</summary>
    Png,

    /// <summary>A PNG of the channels as they are stored, which is what a texture edited and imported again should start from.</summary>
    PngStored,

    /// <summary>A DDS of every mip in the stored format, untouched.</summary>
    Dds,
}
