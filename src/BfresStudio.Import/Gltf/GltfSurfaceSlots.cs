using System.Numerics;
using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>Fills a glTF material from what a game's shader draws a surface with.</summary>
/// <remarks>
/// Only what glTF can read as the game does is written. A colour texture is the base colour, with the dyes that cover the whole surface and its opacity as the factor; a normal map, an occlusion map read from
/// red and an emission colour texture go to their own slots, and the texture matrices become <c>KHR_texture_transform</c>. Roughness and metalness are single values, as glTF reads them from channels the games
/// do not store them in. A glow that a mask shapes, a mask that dyes only part of the surface, and any texture read from a channel glTF does not read are left out.
/// </remarks>
internal sealed class GltfSurfaceSlots(GltfPictures pictures)
{
    public const string Transform = "KHR_texture_transform", EmissiveStrength = "KHR_materials_emissive_strength";

    public HashSet<string> Extensions { get; } = [];

    public void Write(JsonObject material, JsonObject pbr, Surface surface)
    {
        if (surface.Albedo is { } colour && Slot(colour, false) is { } texture) pbr["baseColorTexture"] = texture;
        Vector4 factor = new(surface.Colour ?? Vector3.One, surface.OpacityValue ?? 1f);
        foreach (SurfaceDye dye in surface.Dyes.Where(d => d.Mask is null)) factor *= new Vector4(dye.Colour, 1f);
        if (factor != Vector4.One) pbr["baseColorFactor"] = new JsonArray(Clamped(factor.X), Clamped(factor.Y), Clamped(factor.Z), Clamped(factor.W));
        pbr["metallicFactor"] = surface.MetalValue ?? (surface.AllMetal ? 1f : 0f);
        pbr["roughnessFactor"] = surface.RoughnessValue ?? 1f;
        if (surface.Normal is { } normal && Slot(normal, true) is { } bump) material["normalTexture"] = bump;
        if (surface.Occlusion is { Channel: 0 } occlusion && Slot(occlusion, false) is { } cavity) material["occlusionTexture"] = cavity;
        if (surface.Glow is { Mask: null } glow) Glow(material, glow);
    }

    // Colours above 1 are the factor over a strength.
    private void Glow(JsonObject material, SurfaceGlow glow)
    {
        float strength = MathF.Max(1f, MathF.Max(glow.Tint.X, MathF.Max(glow.Tint.Y, glow.Tint.Z)));
        if (glow.Tint == Vector3.Zero || Slot(glow.Map, false) is not { } texture) return;
        material["emissiveTexture"] = texture;
        material["emissiveFactor"] = new JsonArray(Clamped(glow.Tint.X / strength), Clamped(glow.Tint.Y / strength), Clamped(glow.Tint.Z / strength));
        if (strength <= 1f) return;
        material["extensions"] = new JsonObject { [EmissiveStrength] = new JsonObject { ["emissiveStrength"] = strength } };
        Extensions.Add(EmissiveStrength);
    }

    public JsonObject? Slot(SurfaceMap map, bool normal)
    {
        if (pictures.Texture(map.Texture, normal) is not { } index) return null;
        JsonObject slot = new() { ["index"] = index };
        if (map.Uv > 0) slot["texCoord"] = map.Uv;
        if (Moved(map.Transform) is { } moved)
        {
            slot["extensions"] = new JsonObject { [Transform] = moved };
            Extensions.Add(Transform);
        }

        return slot;
    }

    // Offset, rotation and scale, as glTF takes them (scaled, then turned). A matrix the games scale after turning by uneven amounts cannot be said that way, and is null, as is the plain matrix.
    internal static JsonObject? Moved(Matrix3x2 m)
    {
        if (m == Matrix3x2.Identity) return null;
        float sx = MathF.Sqrt(m.M11 * m.M11 + m.M12 * m.M12);
        if (sx < 1e-6f) return null;
        float turn = MathF.Atan2(-m.M12, m.M11), sy = (m.M11 * m.M22 - m.M12 * m.M21) / sx;
        var (sin, cos) = MathF.SinCos(turn);
        if (MathF.Abs(m.M21 - sy * sin) > 1e-3f || MathF.Abs(m.M22 - sy * cos) > 1e-3f) return null;
        return new JsonObject { ["offset"] = new JsonArray(m.M31, m.M32), ["rotation"] = turn, ["scale"] = new JsonArray(sx, sy) };
    }

    private static float Clamped(float value) => Math.Clamp(value, 0f, 1f);
}
