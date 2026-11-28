using System.Numerics;

namespace BfresStudio;

/// <summary>What the textured view draws a material with: the texture, and where it matters the channel, behind each part of the surface.</summary>
/// <remarks>A part that is null has no texture behind it, and the view's shader of the game gives it its value here, or a plain one. A game's reading fills the parts its shader draws. Textures are named as the material names them, and colours are linear.</remarks>
public sealed record Surface(SurfaceMap? Albedo, SurfaceMap? Normal, SurfaceMap? Specular, SurfaceMap? Metal, SurfaceMap? Opacity, SurfaceGlow? Glow = null)
{
    public SurfaceMap? Roughness { get; init; }

    public SurfaceMap? Occlusion { get; init; }

    // A second normal map and occlusion that are laid over the first ones, as a weave is over a garment's folds.
    public SurfaceMap? DetailNormal { get; init; }

    public SurfaceMap? DetailOcclusion { get; init; }

    public SurfaceOverlay? Overlay { get; init; }

    // The colour of a surface with no albedo texture.
    public Vector3? Colour { get; init; }

    public float? RoughnessValue { get; init; }

    public float? MetalValue { get; init; }

    public float? OpacityValue { get; init; }

    // The colour light takes on where it passes into the surface and out again, as it does through skin.
    public Vector3? Scatter { get; init; }

    public SurfaceSheen? Sheen { get; init; }

    public MaterialBlend Blend { get; init; }
}

/// <summary>One texture behind a part of a surface: where it is read from and how it is laid on the shape.</summary>
/// <remarks>
/// <see cref="Channel"/> is 0 to 3 for red, green, blue and alpha, as the texture reads after its own channel selectors; it says nothing for an albedo, which is read for its colour, or a normal map, which is read for its red and green.
/// <see cref="Uv"/> is 0 for the shape's first texture coordinates and 1 for its second, and <see cref="Tiling"/> scales them by its X and Y and then shifts them by its Z and W.
/// </remarks>
public sealed record SurfaceMap(string Texture, int Channel = 0, int Uv = 0)
{
    public Vector4 Tiling { get; init; } = new(1, 1, 0, 0);
}

/// <summary>What a surface gives off by itself: a texture and the colour it is multiplied by.</summary>
/// <remarks>The tint holds linear values, none above 1.</remarks>
public sealed record SurfaceGlow(SurfaceMap Map, Vector3 Tint);

/// <summary>A second colour texture that covers the albedo where a mask says so, as an iris covers the white of an eye.</summary>
/// <remarks>The mask is read from its channel.</remarks>
public sealed record SurfaceOverlay(SurfaceMap Map, SurfaceMap Mask);

/// <summary>The pale rim of cloth and skin seen at a slant.</summary>
/// <remarks>Toward the rim the colour is multiplied by up to <see cref="Scale"/>, and <see cref="Power"/> says how narrow the rim is.</remarks>
public sealed record SurfaceSheen(float Power, float Scale);
