using System.Numerics;

namespace BfresStudio;

/// <summary>Works out which texture and channel of a Tears of the Kingdom material feeds each part of its surface, from the shader options and sampler assignments the game goes by.</summary>
/// <remarks>
/// A colour option (<c>o_normal_color</c> and the like) from 0 to 7 names one of the shader's texture slots, and the material's sampler assignments say which of its samplers fills that slot. A channel option (10, 20, 30, 40) picks red, green, blue or alpha.
/// So a normal map's blue can be the specular mask of one material while an <c>_Spm</c> texture's red is that of another. A normal map is read for its red and green alone.
/// A higher colour option is a value the shader computes; the reading then takes the sampler that usually holds that part (<c>_a0</c>, <c>_n0</c>, <c>_s0</c>, <c>_mt0</c>), or nothing.
/// A material that emits glows with the texture its emission option names; a computed one glows with the <c>_e0</c> texture, tinted by <c>p_const_color0</c>, or by <c>p_const_color1</c> where the first is white or the value is 206. The values 201 to 203 are dark while <c>p_const_value0</c> is zero.
/// A slot whose <c>o_textureN_texcoord</c> is 1 is laid on by the second texture coordinates. Only materials of the <c>material</c> shader archive are read.
/// </remarks>
public static class TotkSurface
{
    private const string Unset = "<Default Value>";

    // The shader's texture slots in the order the colour options number them.
    private static readonly string[] Slots = ["_a0", "_s0", "_n0", "_e0", "_t0", "_a1", "_s1", "_n1"];

    public static Surface? Read(MaterialData material)
    {
        if (material.ShaderArchive != "material") return null;
        SurfaceMap? albedo = InSlot(material, Option(material, "o_albedo_color", "0")) ?? (AlbedoPicker.Pick(material) is { } picked ? new SurfaceMap(picked) : null);
        return new Surface(albedo, Normal(material), Specular(material), Metal(material), Opacity(material, albedo), Glow(material));
    }

    private static SurfaceMap? Normal(MaterialData material)
    {
        if (Option(material, "o_enable_normalmap", "1") is "0" or "False") return null;
        string code = Option(material, "o_normal_color", "2");
        return IsSlot(code) ? InSlot(material, code) : Bound(material, "_n0");
    }

    private static SurfaceMap? Specular(MaterialData material)
    {
        string code = Option(material, "o_specmask_scaler", "0");
        if (code == "0") return null;
        if (!IsSlot(code)) return Bound(material, "_s0");
        return Channel(Option(material, "o_specular_channel", "10")) is { } channel ? InSlot(material, code) is { } map ? map with { Channel = channel } : null : null;
    }

    // 0 and 402 are constants. The game's programs for 3 sample no texture either, so it is treated like a computed value.
    private static SurfaceMap? Metal(MaterialData material)
    {
        string code = Option(material, "o_metal_color", "402");
        if (code is "0" or "402") return null;
        int? channel = Channel(Option(material, "o_metal_channel", "10"));
        if (code != "3" && IsSlot(code)) return channel is { } picked && InSlot(material, code) is { } map ? map with { Channel = picked } : null;
        // A computed metal reads a metal texture, or else the green of an _Spm where the material says the metal is in a green.
        return Bound(material, "_mt0") ?? (channel == 1 && Bound(material, "_s0") is { } spm ? spm with { Channel = 1 } : null);
    }

    // 402 is opaque; anything that does not name a bound slot is read from the albedo's alpha.
    private static SurfaceMap? Opacity(MaterialData material, SurfaceMap? albedo)
    {
        string code = Option(material, "o_transparency_color", "0");
        if (code == "402") return null;
        return InSlot(material, code) is { } map && Channel(Option(material, "o_transparency_channel", "40")) is { } channel ? map with { Channel = channel } : albedo is null ? null : albedo with { Channel = 3 };
    }

    // The formulas of the computed values differ between materials; nearly all of them tint the _e0 texture by one of the first two colours.
    private static SurfaceGlow? Glow(MaterialData material)
    {
        if (Option(material, "o_enable_emission", "0") is not ("1" or "True")) return null;
        string code = Option(material, "o_emission_color", "0");
        if (IsSlot(code)) return InSlot(material, code) is { } direct ? new SurfaceGlow(direct, Vector3.One) : null;
        // These three multiply their whole glow by the first value, which the game raises from zero while it plays.
        if (code is "201" or "202" or "203" && Param(material, "p_const_value0") is { X: 0 }) return null;
        return Bound(material, "_e0") is { } map ? new SurfaceGlow(map, Tint(material, code)) : null;
    }

    // A tint brighter than white keeps its hue and is brought down to full strength.
    private static Vector3 Tint(MaterialData material, string code)
    {
        Vector3 first = Color(material, "p_const_color0");
        Vector3 tint = code == "206" || Vector3.Distance(first, Vector3.One) < 0.01f ? Color(material, "p_const_color1") : first;
        return tint / MathF.Max(1, MathF.Max(tint.X, MathF.Max(tint.Y, tint.Z)));
    }

    private static Vector3 Color(MaterialData material, string name) => Param(material, name) is { } value ? new Vector3(value.X, value.Y, value.Z) : Vector3.One;

    private static Vector4? Param(MaterialData material, string name) => material.Params?.Where(p => p.Key == name).Select(p => (Vector4?)p.Value).FirstOrDefault();

    // 0 is what a channel option holds when nothing was chosen, and reads red.
    private static int? Channel(string code) => code switch { "0" or "10" => 0, "20" => 1, "30" => 2, "40" => 3, _ => null };

    private static bool IsSlot(string code) => code.Length == 1 && code[0] is >= '0' and <= '7';

    private static SurfaceMap? InSlot(MaterialData material, string code)
    {
        if (!IsSlot(code)) return null;
        int slot = code[0] - '0';
        return Texture(material, Filling(material, slot)) is { } texture ? new SurfaceMap(texture, Uv: UvOf(material, slot)) : null;
    }

    // The texture of one of the material's samplers, laid on as the first slot it fills is.
    private static SurfaceMap? Bound(MaterialData material, string sampler)
    {
        if (Texture(material, sampler) is not { } texture) return null;
        int slot = Enumerable.Range(0, Slots.Length).FirstOrDefault(i => Filling(material, i) == sampler, -1);
        return new SurfaceMap(texture, Uv: slot < 0 ? 0 : UvOf(material, slot));
    }

    private static string Filling(MaterialData material, int slot)
    {
        string? assigned = material.SamplerAssigns?.FirstOrDefault(a => a.Key == Slots[slot]).Value;
        return assigned is null or "" or Unset ? Slots[slot] : assigned;
    }

    private static int UvOf(MaterialData material, int slot) => Option(material, $"o_texture{slot}_texcoord", "0") == "1" ? 1 : 0;

    private static string? Texture(MaterialData material, string sampler) =>
        material.Textures.FirstOrDefault(t => t.Sampler == sampler && t.Texture.Length > 0 && !t.Texture.Equals("dummy", StringComparison.OrdinalIgnoreCase))?.Texture;

    private static string Option(MaterialData material, string name, string fallback)
    {
        string? value = material.Options.FirstOrDefault(o => o.Key == name).Value;
        return value is null or Unset ? fallback : value;
    }
}
