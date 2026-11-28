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

    // Colours the albedo is multiplied by, each laid over the ones before it.
    public IReadOnlyList<SurfaceDye> Dyes { get; init; } = [];

    // Metal all over, with no texture to say where.
    public bool AllMetal { get; init; }

    // Skin takes a tighter, fainter shine than other surfaces do.
    public bool Skin { get; init; }

    // Hair catches a highlight along its strands.
    public bool Hair { get; init; }

    // An eyeball takes its light flatter than other surfaces, and dimmer from afar.
    public bool Eyeball { get; init; }

    // How far off the shine still shows, 1 being what most surfaces have.
    public float ShineReach { get; init; } = 1;

    // The fine grain the shine is broken into.
    public SurfaceGrain? Grain { get; init; }

    public SurfaceGlint? Glint { get; init; }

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
/// <remarks>The tint holds linear values, and where they are far above 1 the glow burns toward white. A mask, read from its channel, says where the glow is.</remarks>
public sealed record SurfaceGlow(SurfaceMap Map, Vector3 Tint)
{
    public SurfaceMap? Mask { get; init; }
}

/// <summary>A colour the albedo is multiplied by where a mask says so, as a garment takes its dye.</summary>
/// <remarks>With no mask the colour covers the whole surface. The mask is read from its channel, and the colour holds linear values, none above 1.</remarks>
public sealed record SurfaceDye(Vector3 Colour, SurfaceMap? Mask = null);

/// <summary>The fine grain that breaks a surface's shine into strokes, as pencil lines break up a wash: thin parallel stripes repeated across the shape.</summary>
/// <remarks>
/// <see cref="Uv"/> names the texture coordinates the stripes are laid on, as a <see cref="SurfaceMap"/>'s does. <see cref="Count"/> is how many of them lie across one unit of those coordinates, measured in the
/// direction <see cref="Turn"/> points, in radians from their first axis toward their second. <see cref="Start"/> is how many stripes along the coordinates' origin lies.
/// </remarks>
public sealed record SurfaceGrain(int Uv, float Count, float Turn, float Start = 0);

/// <summary>The white spots an eye catches the light in.</summary>
/// <remarks>
/// The spots are measured on the first texture coordinates, taken from their middle, turned by <see cref="Turn"/> radians as a <see cref="SurfaceGrain"/> is and multiplied by twice <see cref="Spread"/>.
/// <see cref="Strength"/> says how bright they are.
/// </remarks>
public sealed record SurfaceGlint(Vector2 Spread, float Turn, float Strength, SurfaceSpot First, SurfaceSpot? Second = null);

/// <summary>One spot of a <see cref="SurfaceGlint"/>.</summary>
/// <remarks>
/// The larger <see cref="Scale"/> is, the smaller the spot. <see cref="Offset"/> divided by it is how far from the middle the spot lies: on the sun's side and above where positive, the other way where negative.
/// </remarks>
public sealed record SurfaceSpot(float Scale, float Offset);

/// <summary>A second colour texture that covers the albedo where a mask says so, as an iris covers the white of an eye.</summary>
/// <remarks>The mask is read from its channel.</remarks>
public sealed record SurfaceOverlay(SurfaceMap Map, SurfaceMap Mask);

/// <summary>The pale rim of cloth and skin seen at a slant.</summary>
/// <remarks>Toward the rim the colour is multiplied by up to <see cref="Scale"/>, and <see cref="Power"/> says how narrow the rim is.</remarks>
public sealed record SurfaceSheen(float Power, float Scale);
