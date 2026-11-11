namespace BfresStudio;

/// <summary>Which game's texture habits to follow: they differ, the Switch 1 title keeps its textures in BC formats and the Switch 2 one mostly in ASTC.</summary>
public enum TextureGame
{
    Totk,
    Oot,
}

/// <summary>A texture's storage format as the rules name it: a family (<c>BC1</c>, <c>BC5</c>, <c>ASTC_8x5</c>, <c>R8</c>) and whether it holds colour in sRGB.</summary>
public readonly record struct TextureTarget(string Family, bool Srgb)
{
    public override string ToString() => Srgb ? Family + "/srgb" : Family;

    /// <summary>Reads what <see cref="ToString"/> wrote.</summary>
    public static TextureTarget Parse(string text) => text.EndsWith("/srgb", StringComparison.Ordinal) ? new TextureTarget(text[..^5], true) : new TextureTarget(text, false);
}
