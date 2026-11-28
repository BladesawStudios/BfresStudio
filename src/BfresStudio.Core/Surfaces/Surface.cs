namespace BfresStudio;

/// <summary>What the textured view draws a material with: the texture, and where it matters the channel, behind each part of the surface.</summary>
/// <remarks>A part that is null has no texture behind it, and the game's shader of the view gives it a plain value. Textures are named as the material names them.</remarks>
public sealed record Surface(SurfaceMap? Albedo, SurfaceMap? Normal, SurfaceMap? Specular, SurfaceMap? Metal, SurfaceMap? Opacity, SurfaceGlow? Glow = null);

/// <summary>One texture behind a part of a surface: where it is read from and by which texture coordinates.</summary>
/// <remarks>
/// <see cref="Channel"/> is 0 to 3 for red, green, blue and alpha, as the texture reads after its own channel selectors; it says nothing for an albedo, which is read for its colour, or a normal map, which is read for its red and green.
/// <see cref="Uv"/> is 0 for the shape's first texture coordinates and 1 for its second.
/// </remarks>
public sealed record SurfaceMap(string Texture, int Channel = 0, int Uv = 0);

/// <summary>What a surface gives off by itself: a texture and the colour it is multiplied by.</summary>
/// <remarks>The tint holds linear values, none above 1.</remarks>
public sealed record SurfaceGlow(SurfaceMap Map, System.Numerics.Vector3 Tint);
