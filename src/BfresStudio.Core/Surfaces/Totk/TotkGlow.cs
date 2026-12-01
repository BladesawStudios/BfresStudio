using System.Numerics;

namespace BfresStudio;

/// <summary>What a Tears of the Kingdom material gives off by itself.</summary>
/// <remarks>
/// <para>An emitter glows with the texture <c>o_emission_color</c> names. Computed values glow with <c>_e0</c> in colour 0, or colour 1 where colour 0 is white or the value is 206; a <c>_t0</c> slot
/// holding an <c>_em</c> sampler masks it.</para>
/// <para>Strength: 200, 201 and 203 follow <c>p_const_value0</c> and 207 <c>p_const_value2</c>. 202 follows <c>p_const_value1</c> on objects (<c>o_material_behave</c> 2 or 10) with an empty
/// <c>_t0</c>, else <c>p_const_value0</c>. 201 to 203 are dark while <c>p_const_value0</c> is zero, and 201 on skin and hair (101 and 100) while <c>p_const_value5</c> and <c>p_const_value7</c> are.
/// Other computed values are capped at full and shown at a usual strength.</para>
/// </remarks>
internal static class TotkGlow
{
    // For computed glows whose strength isn't read.
    private const float Usual = 3;

    public static bool Emits(MaterialData material) => material.Option("o_enable_emission", "0") is "1" or "True";

    public static SurfaceGlow? Read(MaterialData material)
    {
        if (!Emits(material)) return null;
        TotkSlots slots = new(material);
        string code = material.Option("o_emission_color", "0");
        if (TotkSlots.IsSlot(code)) return slots.Selected(code) is { } direct ? new SurfaceGlow(direct, Vector3.One) : null;
        if (code is "201" or "202" or "203" && material.Param("p_const_value0") is { X: 0 }) return null;
        if (code == "201" && Unlit(material)) return null;
        if (slots.Bound("_e0") is not { } map) return null;
        Vector3 tint = Tint(material, slots, code);
        if (tint == Vector3.Zero) return null;
        SurfaceMap? mask = slots.Filling(4).StartsWith("_em", StringComparison.Ordinal) ? slots[4] : null;
        return new SurfaceGlow(map, tint) { Mask = mask };
    }

    // Skin and hair scale 201's light by two values of their own.
    private static bool Unlit(MaterialData material) =>
        material.Option("o_material_behave", "0") is "100" or "101" && material.Param("p_const_value5") is { X: 0 } && material.Param("p_const_value7") is { X: 0 };

    private static Vector3 Tint(MaterialData material, TotkSlots slots, string code)
    {
        Vector3 first = slots.Colour(0);
        Vector3 colour = code == "206" || Vector3.Distance(first, Vector3.One) < 0.01f ? slots.Colour(1) : first;
        bool plainObject = material.Option("o_material_behave", "0") is "2" or "10" && slots[4] is null;
        string? strength = code switch
        {
            "202" when plainObject => "p_const_value1",
            "200" or "201" or "202" or "203" => "p_const_value0",
            "207" => "p_const_value2",
            _ => null,
        };
        if (strength is null) return colour * (Usual / MathF.Max(1, MathF.Max(colour.X, MathF.Max(colour.Y, colour.Z))));
        return colour * MathF.Max(0, material.Param(strength)?.X ?? 1);
    }
}
