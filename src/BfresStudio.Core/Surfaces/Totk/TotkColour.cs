using System.Numerics;

namespace BfresStudio;

/// <summary>The colours a Tears of the Kingdom material brings itself: the one that stands in for its albedo, and the ones its albedo is multiplied by.</summary>
/// <remarks>
/// <para><c>o_albedo_color</c> 100 to 105 is material colour 0 to 5 with no texture. Skin (101) is multiplied by colour 1 for 203 and 207, and for 203 by colours 2 and 3 where <c>_t0</c> and
/// <c>_a1</c> say so. 200 multiplies by colour 1 where <c>_t0</c> is empty, and outside skin <c>_e0</c> too.</para>
/// <para>Other non-emitting 201 to 203 dye with as many of colours 1 to 3 as the value is past 200, each where <c>_e0</c>, <c>_t0</c> or <c>_a1</c> says so. White or brighter dyes nothing.</para>
/// </remarks>
internal static class TotkColour
{
    public static Vector3? Constant(MaterialData material, string code) =>
        int.TryParse(code, out int value) && value is >= 100 and <= 105 ? new TotkSlots(material).Colour(value - 100) : null;

    public static IReadOnlyList<SurfaceDye> Dyes(MaterialData material, string code)
    {
        if (!int.TryParse(code, out int value) || value < 200) return [];
        TotkSlots slots = new(material);
        bool skin = TotkSurface.IsSkin(material);
        List<SurfaceDye> dyes = [];
        bool whole = (skin && value is 203 or 207) || (value == 200 && slots[4] is null && (skin || slots[3] is null));
        if (whole && Dyeing(slots, 1) is { } own) dyes.Add(new SurfaceDye(own));
        int first = skin ? 2 : 1, last = value is >= 201 and <= 203 && (!skin || value == 203) && !TotkGlow.Emits(material) ? value - 200 : 0;
        for (int number = first; number <= last; number++)
        {
            if (slots[number + 2] is { } mask && Dyeing(slots, number) is { } colour) dyes.Add(new SurfaceDye(colour, mask));
        }

        return dyes;
    }

    private static Vector3? Dyeing(TotkSlots slots, int number)
    {
        Vector3 colour = slots.Colour(number);
        bool white = Vector3.Distance(colour, Vector3.One) < 0.01f;
        return !white && MathF.Max(colour.X, MathF.Max(colour.Y, colour.Z)) <= 1 ? colour : null;
    }
}
