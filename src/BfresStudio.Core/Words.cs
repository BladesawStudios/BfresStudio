namespace BfresStudio;

/// <summary>Words for the user that change with what they say.</summary>
/// <remarks>A count is written with its noun in the singular or the plural.</remarks>
public static class Words
{
    // "1 bone", "2 bones"; a noun that does not just take an s gives its plural.
    public static string Count(int count, string one, string? many = null) => $"{count:N0} {(count == 1 ? one : many ?? one + "s")}";
}
