namespace BfresStudio;

/// <summary>Plain names for the values of shader options the studio knows the meaning of.</summary>
/// <remarks>
/// A value with no entry has none. The first five of <c>o_material_behave</c> (Tears of the Kingdom) are what <see cref="TotkSurface"/> goes by; the others are read from what the game puts them on, and are marked
/// as likely. Ocarina of Time's <c>o_special_material_behave</c> is what <see cref="OotSurface"/> goes by, and its <c>*_select</c> options all share one scheme of codes. Breath of the Wild has none: its options are
/// a graph of codes nothing here reads.
/// </remarks>
public static class OptionGlossary
{
    private static readonly Dictionary<(string Name, string Value), string> Names = new()
    {
        [("o_material_behave", "1")] = "all metal",
        [("o_material_behave", "2")] = "standard object",
        [("o_material_behave", "10")] = "creature or character part",
        [("o_material_behave", "100")] = "hair",
        [("o_material_behave", "101")] = "skin",
        [("o_material_behave", "102")] = "glass and special surfaces (likely)",
        [("o_material_behave", "103")] = "water (likely)",
        [("o_material_behave", "104")] = "eyeball",
        [("o_material_behave", "105")] = "plants and foliage (likely)",
        [("o_special_material_behave", "4")] = "skin",
        [("o_special_material_behave", "5")] = "hair",
        [("o_special_material_behave", "6")] = "frozen",
        [("o_special_material_behave", "8")] = "eye",
    };

    // Null when it has none.
    public static string? Of(string name, string value) => Names.GetValueOrDefault((name, value)) ?? (name.EndsWith("_select", StringComparison.Ordinal) ? Selected(name, value) : null);

    // What picks a part of an Ocarina of Time surface: a texture slot, a parameter of the material, or a value the shader works out.
    private static string? Selected(string name, string value)
    {
        if (!int.TryParse(value, out int code)) return null;
        return code switch
        {
            300 when name == "ns_ao_select" => "none",
            >= 0 and <= 7 => $"texture slot {code}",
            >= 100 and <= 109 => $"scalar parameter {code - 100}",
            >= 110 and <= 119 => $"colour parameter {code - 110}",
            >= 200 => "worked out by the shader",
            _ => null,
        };
    }

    // The value with its name after it, as a list shows it.
    public static string Described(string name, string value) => Of(name, value) is { } text ? $"{value}: {text}" : value;
}
