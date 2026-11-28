using System.Numerics;

namespace BfresStudio;

/// <summary>Works out which texture and channel of a Tears of the Kingdom material feeds each part of its surface, from the shader options and sampler assignments the game goes by.</summary>
/// <remarks>
/// A colour option (<c>o_normal_color</c> and the like) from 0 to 7 names one of the shader's texture slots, and a channel option picks a channel of it (<see cref="TotkSlots"/>).
/// So a normal map's blue can be the specular mask of one material while an <c>_Spm</c> texture's red is that of another. A normal map is read for its red and green alone.
/// A higher colour option is a value the shader computes; the reading then takes the sampler that usually holds that part (<c>_a0</c>, <c>_n0</c>, <c>_s0</c>, <c>_mt0</c>), or nothing.
/// The material's own colours are read by <see cref="TotkColour"/>, its glow by <see cref="TotkGlow"/> and the spots of an eye by <see cref="TotkGlint"/>. Only materials of the <c>material</c> shader archive are read.
/// A material whose <c>o_material_behave</c> is 100 is hair, one where it is 101 is skin, one where it is 104 is an eyeball, and one where it is 1 is metal all over unless <c>o_metal_color</c> says it has none.
/// Each step of <c>o_chara_size</c> above 2 doubles how far off the shine shows, and each step below halves it.
/// One that emits and whose <c>o_albedo_color</c> is 400, as the energy strings of constructs and the highlight layers of eyes are, shows what lies behind it, and is read as its glow alone, added to that.
/// Where <c>o_enable_ao</c> is on and <c>o_ao_color</c> names a slot, that texture is the occlusion, which holds the lines painted into skin and cloth.
/// Where <c>o_specular_hair</c> is 1 the shine has a grain, laid on the texture coordinates <c>o_texcoord_toon_spec_mapping</c> names (0 or 1) through the matrix <c>o_texcoord_toon_spec_srt</c> numbers, of which the first scale, the turn and the first shift place the stripes.
/// </remarks>
public static class TotkSurface
{
    public static Surface? Read(MaterialData material)
    {
        if (material.ShaderArchive != "material") return null;
        TotkSlots slots = new(material);
        string code = material.Option("o_albedo_color", "0");
        // 400 is what lies behind the surface, which only a glow can be laid over here.
        if (code == "400" && TotkGlow.Emits(material))
            return new Surface(null, null, null, null, null, TotkGlow.Read(material)) { Colour = Vector3.Zero, Blend = MaterialBlend.Additive };
        SurfaceMap? texture = slots.Selected(code) ?? (AlbedoPicker.Pick(material) is { } picked ? new SurfaceMap(picked) : null);
        bool allMetal = IsAllMetal(material);
        // A colour that stands in for the albedo leaves the texture to the opacity alone.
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

    // Each step of the character size doubles it, from the 2 of materials that say nothing.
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

    // Read only where it is turned on and names a slot; the values the game computes for it are not.
    private static SurfaceMap? Occlusion(MaterialData material, TotkSlots slots)
    {
        if (material.Option("o_enable_ao", "0") is not ("1" or "True")) return null;
        return TotkSlots.Channel(material.Option("o_ao_channel", "10")) is { } channel && slots.Selected(material.Option("o_ao_color", "0")) is { } map ? map with { Channel = channel } : null;
    }

    // The other mappings take coordinates the game works out from the view, which are not drawn here.
    private static SurfaceGrain? Grain(MaterialData material)
    {
        string mapping = material.Option("o_texcoord_toon_spec_mapping", "0"), matrix = $"p_tex_srt{material.Option("o_texcoord_toon_spec_srt", "")}";
        if (material.Option("o_specular_hair", "0") != "1" || mapping is not ("0" or "1") || material.Param(matrix) is not { } value) return null;
        // The game draws stripes, so only the first row of the matrix counts: its scale and shift, about the middle of the coordinates.
        var (sin, cos) = MathF.SinCos(material.Turn(matrix));
        return new SurfaceGrain(mapping == "1" ? 1 : 0, value.X, material.Turn(matrix), value.X * (0.5f - 0.5f * cos - 0.5f * sin - value.Z));
    }

    // 0 and 402 are constants. The game's programs for 3 sample no texture either, so it is treated like a computed value.
    private static SurfaceMap? Metal(MaterialData material, TotkSlots slots)
    {
        string code = material.Option("o_metal_color", "402");
        if (code is "0" or "402") return null;
        int? channel = TotkSlots.Channel(material.Option("o_metal_channel", "10"));
        if (code != "3" && TotkSlots.IsSlot(code)) return channel is { } picked && slots.Selected(code) is { } map ? map with { Channel = picked } : null;
        // A computed metal reads a metal texture, or else the green of an _Spm where the material says the metal is in a green.
        return slots.Bound("_mt0") ?? (channel == 1 && slots.Bound("_s0") is { } spm ? spm with { Channel = 1 } : null);
    }

    // 402 is opaque; anything that does not name a bound slot is read from the albedo texture's alpha.
    private static SurfaceMap? Opacity(MaterialData material, TotkSlots slots, SurfaceMap? albedo)
    {
        string code = material.Option("o_transparency_color", "0");
        if (code == "402") return null;
        return slots.Selected(code) is { } map && TotkSlots.Channel(material.Option("o_transparency_channel", "40")) is { } channel ? map with { Channel = channel }
            : albedo is null ? null : albedo with { Channel = 3 };
    }
}
