using System.Numerics;

namespace BfresStudio.Rendering;

/// <summary>What a game's shader of the view is given for one material: its textures in the order of their units, and its other uniforms.</summary>
/// <remarks>
/// <see cref="Values"/> sets the uniforms that are not textures on the game's program. A <see cref="Sun"/> is the direction toward a light whose shadows the program reads; the view then draws a
/// <see cref="ShadowMap"/> from it, and the texture of the part named <c>opacity</c> says where the material lets that light through.
/// </remarks>
internal sealed record ShadingBinding(IReadOnlyList<ShadingTexture> Textures, Action<ShaderProgram> Values, MaterialBlend Blend = MaterialBlend.Opaque)
{
    public Vector3? Sun { get; init; }
}

/// <summary>One texture of a <see cref="ShadingBinding"/>, for which the program has a <c>Map</c> sampler and may have a <c>Uv</c> and a <c>Tiling</c> uniform, each named after the part of the surface.</summary>
/// <remarks>A part with no texture on the card has handle 0 and an empty channel mask.</remarks>
internal readonly record struct ShadingTexture(string Part, uint Texture, Vector4 Mask, float Uv, Vector4 Tiling)
{
    public static ShadingTexture Of(string part, SurfaceMap? map, TextureSet textures) =>
        map is not null && textures.Handle(map.Texture) is var texture and not 0
            ? new ShadingTexture(part, texture, ChannelMask(map.Channel), map.Uv, map.Tiling)
            : new ShadingTexture(part, 0, Vector4.Zero, 0, new Vector4(1, 1, 0, 0));

    private static Vector4 ChannelMask(int channel) => new(channel == 0 ? 1 : 0, channel == 1 ? 1 : 0, channel == 2 ? 1 : 0, channel == 3 ? 1 : 0);
}
