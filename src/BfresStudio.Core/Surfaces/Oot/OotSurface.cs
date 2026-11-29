using System.Numerics;

namespace BfresStudio;

/// <summary>Works out what feeds each part of an Ocarina of Time material's surface, from the shader options, sampler assignments and parameters the game goes by.</summary>
/// <remarks>
/// A <c>ns_*_select</c> option from 0 to 7 names a texture slot, 100 to 109 the parameter <c>ns_param_scalarN</c> and 110 to 119 <c>ns_param_colorN</c>; <see cref="OotRelief"/> reads the parts that shape the light.
/// A higher albedo is computed by the shader. An eye (<c>o_special_material_behave</c> 8) lays its iris from the first slot, enlarged by two scalars, over the white of the sixth where the seventh's red says; hair and brows take the colour halfway between <c>ns_param_color2</c> and <c>3</c>;
/// a see-through surface coloured by the engine is a shade; and anything else shows its first <c>_Alb</c> texture, or <c>ns_param_color0</c> without one.
/// A computed glow is the material's emission texture, and one of the engine's own its emission mask in <c>ns_param_color0</c>. Only materials of the <c>model</c> shading model of the <c>Model</c> archive are read.
/// </remarks>
public static class OotSurface
{
    // Values of o_special_material_behave.
    private const string Skin = "4";
    private const string Hair = "5";
    private const string Frozen = "6";
    private const string Eye = "8";

    public static Surface? Read(MaterialData material)
    {
        if (material is not { ShaderArchive: "Model", ShadingModel: "model" }) return null;
        OotSlots slots = new(material);
        Surface plain = new(null, null, null, null, null, Glow(material, slots)) { Blend = material.Blend };
        Surface surface = OotRelief.Apply(material, slots, plain);
        return Light(material, Opacity(material, slots, Coloured(material, slots, surface)));
    }

    private static Surface Coloured(MaterialData material, OotSlots slots, Surface surface)
    {
        string code = material.Option("ns_albedo_select", "0");
        if (OotRelief.Constant(material, code) is { } flat) return surface with { Colour = Rgb(flat) };
        if (slots.Selected(code) is { } direct) return surface with { Albedo = direct };
        if (code.Length == 1) return surface with { Albedo = AlbedoPicker.Pick(material) is { } picked ? slots.Holding(picked) : null };
        string behaviour = material.Option("o_special_material_behave", "0");
        if (behaviour == Eye && Iris(material, slots) is var (white, iris)) return surface with { Albedo = white, Overlay = iris };
        if (behaviour == Hair) return surface with { Colour = Vector3.Lerp(Color(material, 2), Color(material, 3), 0.5f) };
        // A metal with no colour mirrors nothing either, which leaves the shade alone.
        if (material.Blend == MaterialBlend.Alpha && code == "1000") return surface with { Colour = Vector3.Zero, Metal = null, MetalValue = 1 };
        return slots.OfKind("Alb").FirstOrDefault() is { } first ? surface with { Albedo = first } : surface with { Colour = Color(material, 0) };
    }

    // The iris and its mask are each laid on as their slot is and then sized about the middle of the texture.
    private static (SurfaceMap White, SurfaceOverlay Iris)? Iris(MaterialData material, OotSlots slots)
    {
        if (slots[0] is not { } iris || slots[5] is not { } white || slots[6] is not { } mask) return null;
        float outer = material.Param("ns_param_scalar3")?.X ?? 1;
        float inner = (material.Param("ns_param_scalar2")?.X ?? 0) + outer;
        static Matrix3x2 About(float scale) => Matrix3x2.CreateScale(scale, new Vector2(0.5f));
        return (white, new SurfaceOverlay(iris with { Transform = iris.Transform * About(inner) }, mask with { Transform = mask.Transform * About(outer) }));
    }

    // A computed opacity is read from the colour texture: its alpha, or for a see-through surface the channel the material names.
    private static Surface Opacity(MaterialData material, OotSlots slots, Surface surface)
    {
        string code = material.Option("ns_alpha_select", "0");
        if (OotRelief.Constant(material, code) is { } flat) return surface with { OpacityValue = flat.X };
        int channel = int.TryParse(material.Option("ns_alpha_channel", "3"), out int named) && named is >= 0 and <= 3 ? named : 3;
        if (slots.Selected(code) is { } direct) return surface with { Opacity = direct with { Channel = channel } };
        return (slots.OfKind("Alb").FirstOrDefault() ?? slots[0]) is { } colour ? surface with { Opacity = colour with { Channel = surface.Blend == MaterialBlend.Opaque ? 3 : channel } } : surface;
    }

    // 1000 and 1001 are the engine's own glows. Their emission mask glows in ns_param_color0; so does an _Emc of the second, except on ice and rock (behaviour 6), where it is the glint.
    private static SurfaceGlow? Glow(MaterialData material, OotSlots slots)
    {
        if (material.Option("ns_enable_emission", "False") != "True") return null;
        float strength = MathF.Min(material.Param("ns_emission_intensity")?.X ?? 1, 1);
        if (strength <= 0) return null;
        string code = material.Option("ns_emission_select", "0");
        if (code is "1000" or "1001")
        {
            bool glint = code == "1000" || material.Option("o_special_material_behave", "0") == Frozen;
            SurfaceMap? mask = slots.OfKind("Emm").FirstOrDefault() ?? (glint ? null : slots.OfKind("Emc").FirstOrDefault());
            return mask is null ? null : new SurfaceGlow(mask, Vector3.Min(Color(material, 0), Vector3.One) * strength);
        }

        SurfaceMap? map = slots.Selected(code) ?? (code.Length == 3 && code[0] == '2' ? slots.OfKind("Emc", "Emm").FirstOrDefault() : null);
        return map is null ? null : new SurfaceGlow(map, new Vector3(strength));
    }

    // What the light does besides: into skin, and along the rim of what has a fuzz.
    private static Surface Light(MaterialData material, Surface surface)
    {
        bool scatters = material.Option("ns_enable_sss", "False") == "True" && material.Option("o_special_material_behave", "0") == Skin;
        SurfaceSheen? sheen = material.Option("ns_enable_fuzz", "False") == "True"
            ? new SurfaceSheen(material.Param("ns_fuzz_rim_power")?.X ?? 4, material.Param("ns_fuzz_abledo_scale")?.X ?? 2)
            : null;
        return surface with { Scatter = scatters ? Color(material, 0) : null, Sheen = sheen };
    }

    private static Vector3 Color(MaterialData material, int number) => material.Param($"ns_param_color{number}") is { } value ? Rgb(value) : Vector3.One;

    private static Vector3 Rgb(Vector4 value) => new(value.X, value.Y, value.Z);
}
