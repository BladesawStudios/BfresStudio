namespace BfresStudio;

/// <summary>One set of vertex colours, or of texture coordinates after the first, that an object stores: four floats a vertex for a colour, two for coordinates.</summary>
/// <remarks>The games name colour sets <c>_c0</c>, <c>_c1</c>, ..., further texture coordinates <c>_u1</c>, <c>_u2</c>, ... and those of a lightmap <c>bake</c>.</remarks>
public sealed record VertexChannel(string Name, float[] Values)
{
    private const string Lightmap = "bake";

    public bool Colour => IsColour(Name);

    public int Width => Colour ? 4 : 2;

    public static bool IsColour(string name) => Numbered(name, 'c');

    // The names among some attributes that are channels, in the order a model file holds them: colour sets by number, then texture coordinates by number, then the lightmap's.
    public static IReadOnlyList<string> Ordered(IEnumerable<string> names) =>
        [.. names.Where(n => IsColour(n) || n == Lightmap || Numbered(n, 'u') && n[2] != '0').OrderBy(n => n == Lightmap).ThenBy(n => n, StringComparer.Ordinal)];

    // An object's channels in that order; one that states only a second set of texture coordinates has that.
    public static IReadOnlyList<VertexChannel> Of(ShapeData shape)
    {
        if (shape.Channels is not { } channels) return shape.Uvs1 is { } second ? [new VertexChannel("_u1", second)] : [];
        return [.. Ordered(channels.Select(c => c.Name)).Select(n => channels.First(c => c.Name == n))];
    }

    private static bool Numbered(string name, char kind) => name.Length == 3 && name[0] == '_' && name[1] == kind && char.IsAsciiDigit(name[2]);
}
