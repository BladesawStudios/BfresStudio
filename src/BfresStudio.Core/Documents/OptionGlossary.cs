namespace BfresStudio;

/// <summary>Plain names for the values of shader options the studio knows the meaning of.</summary>
/// <remarks>A value with no entry has none. The first five of <c>o_material_behave</c> are what <see cref="TotkSurface"/> goes by; the others are read from what the game puts them on, and are marked as likely.</remarks>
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
    };

    // Null when it has none.
    public static string? Of(string name, string value) => Names.GetValueOrDefault((name, value));

    // The value with its name after it, as a list shows it.
    public static string Described(string name, string value) => Of(name, value) is { } text ? $"{value}: {text}" : value;
}
