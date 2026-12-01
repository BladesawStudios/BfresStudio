namespace BfresStudio;

/// <summary>Which skin counts a shape may be given instead of its own: raised, never lowered, within the vertex layout it already has.</summary>
/// <remarks>
/// The shader variant follows the skin count, and counts of two to four (or five to eight) read the same vertex attributes. So a shape can claim more bones, up to the top of its group; going down
/// would drop weights and leaving the group would read missing attributes. Prism's rule.
/// </remarks>
public static class SkinFit
{
    public static int Ceiling(int skin) => skin switch { <= 1 => skin, <= 4 => 4, _ => 8 };

    // The lowest skin count the kind is used with that this shape can reach, or null.
    public static int? Target(IEnumerable<int> kindCounts, int skin)
    {
        int ceiling = Ceiling(skin);
        int best = kindCounts.Where(c => c >= skin && c <= ceiling).DefaultIfEmpty(-1).Min();
        return best < 0 ? null : best;
    }
}
