using System.Numerics;

namespace BfresStudio;

/// <summary>Reads the parts of an Ocarina of Time surface that shape the light on it: normal maps, roughness, metal and occlusion.</summary>
/// <remarks>
/// Each part is taken from the slot or parameter its select option names. Where the shader computes it, the textures of the fitting kind stand in: roughness from an <c>_Rgh</c>, <c>_RAH</c> or <c>_RMH</c> texture, metal from an <c>_Mtl</c> or <c>_RMH</c>, occlusion from the <c>_AO</c> textures or an <c>_RAH</c>.
/// The combined maps hold roughness in red, and occlusion (<c>_RAH</c>) or metal (<c>_RMH</c>) in green.
/// A second normal map in the fourth or fifth slot is laid over the first, unless the fourth holds the colour of a second layer; of layered surfaces only the first layer is read.
/// </remarks>
internal static class OotRelief
{
    // The roughness of a surface that says nothing of it.
    private const float PlainRoughness = 0.6f;

    public static Surface Apply(MaterialData material, OotSlots slots, Surface surface) =>
        Occlusion(material, slots, Metal(material, slots, Roughness(material, slots, Normals(material, slots, surface))));

    // The value of a select code that names a parameter; a single value is in X.
    public static Vector4? Constant(MaterialData material, string code) =>
        code.Length == 3 && code[0] == '1' && code[1] is '0' or '1' ? material.Param($"ns_param_{(code[1] == '0' ? "scalar" : "color")}{code[2]}") : null;

    private static Surface Normals(MaterialData material, OotSlots slots, Surface surface)
    {
        if (material.Option("ns_enable_normal_map", "False") != "True") return surface;
        string code = material.Option("ns_normal_map_select", "1");
        if (slots.Selected(code) is { } direct && OotSlots.Is(direct, "Nrm")) return surface with { Normal = direct };
        SurfaceMap? first = OotSlots.Is(slots[1], "Nrm") ? slots[1] : slots.OfKind("Nrm").FirstOrDefault();
        bool layered = OotSlots.Is(slots[3], "Alb");
        SurfaceMap? second = layered ? null : new[] { slots[3], slots[4] }.FirstOrDefault(m => OotSlots.Is(m, "Nrm") && m!.Texture != first?.Texture);
        return surface with { Normal = first, DetailNormal = second };
    }

    private static Surface Roughness(MaterialData material, OotSlots slots, Surface surface)
    {
        string code = material.Option("ns_roughness_select", "2");
        if (Constant(material, code) is { } flat) return surface with { RoughnessValue = flat.X };
        SurfaceMap? map = Packed(slots.Selected(code))
            ?? (OotSlots.Is(slots[2], "Rgh", "RAH", "RMH", "Gn0", "Gn2") ? slots[2] : slots.OfKind("Rgh", "RAH", "RMH").FirstOrDefault());
        if (map is null) return surface with { RoughnessValue = PlainRoughness };
        int channel = OotSlots.Is(map, "Rgh", "RAH", "RMH") ? 0 : Channel(material, "ns_roughness_channel");
        return surface with { Roughness = map with { Channel = channel } };
    }

    private static Surface Metal(MaterialData material, OotSlots slots, Surface surface)
    {
        if (material.Option("ns_enable_metalness", "False") != "True") return surface;
        string code = material.Option("ns_metalness_select", "3");
        if (Constant(material, code) is { } flat) return surface with { MetalValue = flat.X };
        if (Packed(slots.Selected(code)) is { } direct)
            return surface with { Metal = direct with { Channel = OotSlots.Is(direct, "RMH") ? 1 : Channel(material, "ns_metalness_channel") } };
        SurfaceMap? map = slots.OfKind("Mtl").FirstOrDefault() ?? (slots.OfKind("RMH").FirstOrDefault() is { } combined ? combined with { Channel = 1 } : null);
        return surface with { Metal = map };
    }

    private static Surface Occlusion(MaterialData material, OotSlots slots, Surface surface)
    {
        if (material.Option("ns_enable_ao", "False") != "True") return surface;
        string code = material.Option("ns_ao_select", "7");
        if (code == "300") return surface;
        if (Packed(slots.Selected(code)) is { } direct)
            return surface with { Occlusion = direct with { Channel = OotSlots.Is(direct, "RAH") ? 1 : Channel(material, "ns_ao_channel") } };
        SurfaceMap[] maps = [.. slots.OfKind("AO").Take(2)];
        if (maps.Length > 0) return surface with { Occlusion = maps[0], DetailOcclusion = maps.Length > 1 ? maps[1] : null };
        return surface with { Occlusion = slots.OfKind("RAH").FirstOrDefault() is { } combined ? combined with { Channel = 1 } : null };
    }

    // A texture that can hold a single value; a colour or a normal map picked for one is the work of a computation this reading does not follow.
    private static SurfaceMap? Packed(SurfaceMap? map) => OotSlots.Is(map, "Alb", "Nrm") ? null : map;

    private static int Channel(MaterialData material, string option) => int.TryParse(material.Option(option, "0"), out int channel) && channel is >= 0 and <= 3 ? channel : 0;
}
