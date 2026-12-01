using System.Numerics;

namespace BfresStudio;

/// <summary>Works out which texture and channel of a Tears of the Kingdom material feeds each part of its surface, from the shader options and sampler assignments the game goes by.</summary>
/// <remarks>
/// <para>Only the <c>material</c> shader archive is read. Colour options (<c>o_normal_color</c> and the like) 0 to 7 name texture slots and channel options pick channels (<see cref="TotkSlots"/>);
/// normal maps use red and green only. Higher values are computed, so the usual sampler for the part (<c>_a0</c>, <c>_n0</c>, <c>_s0</c>, <c>_mt0</c>) stands in, if any. See also
/// <see cref="TotkColour"/>, <see cref="TotkGlow"/> and <see cref="TotkGlint"/>.</para>
/// <para><c>o_material_behave</c>: 100 hair, 101 skin, 104 eyeball, 1 all metal unless <c>o_metal_color</c> says none. Each <c>o_chara_size</c> step above 2 doubles how far the shine shows; each
/// below halves it. An emitter with <c>o_albedo_color</c> 400 (construct energy strings, eye highlights) is only its glow added to what's behind. <c>o_enable_ao</c> with a slot in <c>o_ao_color</c>
/// gives occlusion, which holds the lines painted into skin and cloth. <c>o_specular_hair</c> 1 gives the shine a grain on the coordinates <c>o_texcoord_toon_spec_mapping</c> names (0 or 1), placed
/// by the first scale, turn and first shift of matrix <c>o_texcoord_toon_spec_srt</c>.</para>
/// </remarks>
public static class TotkSurface
{
    public static Surface? Read(MaterialData material)
    {
        if (material.ShaderArchive != "material") return null;
        TotkSlots slots = new(material);
        string code = material.Option("o_albedo_color", "0");
        // 400 is whatever is behind the surface; only a glow can go over it here.
        if (code == "400" && TotkGlow.Emits(material))
            return new Surface(null, null, null, null, null, TotkGlow.Read(material)) { Colour = Vector3.Zero, Blend = MaterialBlend.Additive };
        SurfaceMap? texture = slots.Selected(code) ?? (AlbedoPicker.Pick(material) is { } picked ? slots.Holding(picked) : null);
        bool allMetal = IsAllMetal(material);
        // A constant colour replaces the albedo, whose texture then only gives opacity.
        Vector3? colour = TotkColour.Constant(material, code);
        return new Surface(colour is null ? texture : null, Normal(material, slots), Specular(material, slots), allMetal ? null : Metal(material, slots), Opacity(material, slots, texture), TotkGlow.Read(material))
        {
            Colour = colour,
            Dyes = TotkColour.Dyes(material, code),
            AllMetal = allMetal,
            Skin = IsSkin(material),
            Hair = material.Option("o_material_behave", "0") == "100",
            Eyeball = material.Option("o_material_behave", "0") == "104",
            ShineReach = ShineReach(material),
            Grain = Grain(material),
            Occlusion = Occlusion(material, slots),
            Glint = TotkGlint.Read(material),
        };
    }

    internal static bool IsSkin(MaterialData material) => material.Option("o_material_behave", "0") == "101";

    // Each step of character size doubles it, from a default of 2.
    private static float ShineReach(MaterialData material) => int.TryParse(material.Option("o_chara_size", "2"), out int size) ? MathF.Pow(2, size - 2) : 1;

    private static bool IsAllMetal(MaterialData material) => material.Option("o_material_behave", "0") == "1" && material.Option("o_metal_color", "402") is not ("0" or "402");

    private static SurfaceMap? Normal(MaterialData material, TotkSlots slots)
    {
        if (material.Option("o_enable_normalmap", "1") is "0" or "False") return null;
        string code = material.Option("o_normal_color", "2");
        return TotkSlots.IsSlot(code) ? slots.Selected(code) : slots.Bound("_n0");
    }

    private static SurfaceMap? Specular(MaterialData material, TotkSlots slots)
    {
        string code = material.Option("o_specmask_scaler", "0");
        if (code == "0") return null;
        if (!TotkSlots.IsSlot(code)) return slots.Bound("_s0");
        return TotkSlots.Channel(material.Option("o_specular_channel", "10")) is { } channel && slots.Selected(code) is { } map ? map with { Channel = channel } : null;
    }

    // Only when enabled and naming a slot; computed values aren't read.
    private static SurfaceMap? Occlusion(MaterialData material, TotkSlots slots)
    {
        if (material.Option("o_enable_ao", "0") is not ("1" or "True")) return null;
        return TotkSlots.Channel(material.Option("o_ao_channel", "10")) is { } channel && slots.Selected(material.Option("o_ao_color", "0")) is { } map ? map with { Channel = channel } : null;
    }

    // Other mappings use view-dependent coordinates, which aren't drawn here.
    private static SurfaceGrain? Grain(MaterialData material)
    {
        string mapping = material.Option("o_texcoord_toon_spec_mapping", "0"), matrix = $"p_tex_srt{material.Option("o_texcoord_toon_spec_srt", "")}";
        if (material.Option("o_specular_hair", "0") != "1" || mapping is not ("0" or "1") || material.Param(matrix) is not { } value) return null;
        // Stripes only use the matrix's first row: scale and shift about the middle.
        var (sin, cos) = MathF.SinCos(material.Turn(matrix));
        return new SurfaceGrain(mapping == "1" ? 1 : 0, value.X, material.Turn(matrix), value.X * (0.5f - 0.5f * cos - 0.5f * sin - value.Z));
    }

    // 0 and 402 are constants. The game samples nothing for 3 either, so it counts as computed.
    private static SurfaceMap? Metal(MaterialData material, TotkSlots slots)
    {
        string code = material.Option("o_metal_color", "402");
        if (code is "0" or "402") return null;
        int? channel = TotkSlots.Channel(material.Option("o_metal_channel", "10"));
        if (code != "3" && TotkSlots.IsSlot(code)) return channel is { } picked && slots.Selected(code) is { } map ? map with { Channel = picked } : null;
        // A computed metal uses a metal texture, or an _Spm's green where the material says so.
        return slots.Bound("_mt0") ?? (channel == 1 && slots.Bound("_s0") is { } spm ? spm with { Channel = 1 } : null);
    }

    // 402 is opaque; anything naming no bound slot uses albedo alpha.
    private static SurfaceMap? Opacity(MaterialData material, TotkSlots slots, SurfaceMap? albedo)
    {
        string code = material.Option("o_transparency_color", "0");
        if (code == "402") return null;
        return slots.Selected(code) is { } map && TotkSlots.Channel(material.Option("o_transparency_channel", "40")) is { } channel ? map with { Channel = channel }
            : albedo is null ? null : albedo with { Channel = 3 };
    }
}
