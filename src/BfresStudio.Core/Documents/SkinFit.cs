namespace BfresStudio;

/// <summary>Which skin counts a shape may be given instead of its own: raised, never lowered, within the vertex layout it already has.</summary>
/// <remarks>
/// A shape's skin count says which of a material's shader variants it is drawn with, and the game's shaders read the vertex's bone indices and weights the same way for every count in a group: none and one bone
/// have layouts of their own, two to four bones share the first set of indices and weights, and five to eight add the second. So a shape can be marked as having more bones than it does, up to the top of its
/// group, and then draws with the shader variant of that count. Going down would drop weights the vertices have, and out of a group would read attributes the shape does not carry. (The rule of Prism's SkinFit.)
/// </remarks>
public static class SkinFit
{
    /// <summary>The most a shape of this skin count can be raised to.</summary>
    public static int Ceiling(int skin) => skin switch { <= 1 => skin, <= 4 => 4, _ => 8 };

    /// <summary>The lowest of the counts a kind is used with that a shape of this skin count can have, or null when there is none.</summary>
    public static int? Target(IEnumerable<int> kindCounts, int skin)
    {
        int ceiling = Ceiling(skin);
        int best = kindCounts.Where(c => c >= skin && c <= ceiling).DefaultIfEmpty(-1).Min();
        return best < 0 ? null : best;
    }
}
