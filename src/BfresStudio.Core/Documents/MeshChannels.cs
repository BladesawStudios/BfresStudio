using System.Numerics;

namespace BfresStudio;

/// <summary>Gives an imported mesh the colour sets and further texture coordinates of the object it replaces, or else of the one it is laid out after.</summary>
/// <remarks>
/// Files don't name sets, so they take the object's names in <see cref="VertexChannel.Ordered"/> order. Missing sets keep the replaced values, else white or the first uvs. Colours a tool clamped or
/// rounded are restored.
/// </remarks>
public static class MeshChannels
{
    private const float ColourStep = 6e-3f, AlphaStep = 3e-3f;

    // Drops the white colour set a tool may put first when the material draws none of the mesh's colours.
    public static IReadOnlyList<ColorSet> Colours(ImportedMesh mesh, int expected) => mesh.Colors.Length > expected && mesh.Colors[0].White ? mesh.Colors[1..] : mesh.Colors;

    // Whether a read colour is the stored one, as it was or as another tool keeps it.
    public static bool Alike(Vector4 stored, Vector4 read, bool alpha)
    {
        Vector4 held = Vector4.Clamp(stored, Vector4.Zero, Vector4.One);
        bool Close(int k, float step) => MathF.Abs(read[k] - stored[k]) <= step || MathF.Abs(read[k] - held[k]) <= step;
        return Close(0, ColourStep) && Close(1, ColourStep) && Close(2, ColourStep) && (!alpha || Close(3, AlphaStep));
    }

    // layout is the object whose vertex sets to match. It is null for a model with no objects, which gets both colour sets the games use.
    public static IReadOnlyList<VertexChannel> Of(ImportedMesh mesh, ShapeData? layout, ShapeData? replaced)
    {
        IReadOnlyList<VertexChannel> had = layout is null ? [] : VertexChannel.Of(layout);
        List<string> colours = layout is null ? ["_c0", "_c1"] : [.. had.Where(c => c.Colour).Select(c => c.Name)];
        List<string> coordinates = [.. had.Where(c => !c.Colour).Select(c => c.Name)];
        IReadOnlyList<ColorSet> read = Colours(mesh, colours.Count);
        Name(colours, read.Count, 'c', 0);
        Name(coordinates, mesh.Uvs.Length - 1, 'u', 1);
        Dictionary<string, float[]> stored = replaced is null ? [] : VertexChannel.Of(replaced).ToDictionary(c => c.Name, c => c.Values);
        int[][] sources = replaced is null || stored.Count == 0 ? [] : VertexSources.Of(replaced, mesh);
        return
        [
            .. colours.Select((name, i) => new VertexChannel(name, Colour(mesh.VertexCount, i < read.Count ? read[i] : null, stored.GetValueOrDefault(name), sources))),
            .. coordinates.Select((name, i) => new VertexChannel(name, Coordinates(mesh, i + 1, stored.GetValueOrDefault(name), sources))),
        ];
    }

    private static void Name(List<string> names, int wanted, char kind, int first)
    {
        for (int k = first; names.Count < wanted && k < 10; k++)
            if (!names.Contains($"_{kind}{k}")) names.Add($"_{kind}{k}");
    }

    private static float[] Colour(int count, ColorSet? read, float[]? stored, int[][] sources)
    {
        float[] values = new float[count * 4];
        for (int v = 0; v < count; v++)
        {
            int[] from = stored is not null && v < sources.Length ? sources[v] : [];
            Vector4 Stored(int i) => new(stored![i * 4], stored[i * 4 + 1], stored[i * 4 + 2], stored[i * 4 + 3]);
            Vector4 colour = from.Length > 0 ? Stored(from[0]) : Vector4.One;
            if (read is not null && v < read.Values.Length)
            {
                Vector4 given = read.Values[v];
                colour = Kept(from.Select(Stored), given, read.HasAlpha) ?? new Vector4(given.X, given.Y, given.Z, read.HasAlpha || from.Length == 0 ? given.W : colour.W);
            }

            colour.CopyTo(values, v * 4);
        }

        return values;
    }

    // Prefers a colour stored exactly as read over a brighter one a tool would have clamped to it.
    private static Vector4? Kept(IEnumerable<Vector4> stored, Vector4 read, bool alpha)
    {
        float Apart(Vector4 colour) => Vector4.DistanceSquared(colour, alpha ? read : new Vector4(read.X, read.Y, read.Z, colour.W));
        return stored.Where(c => Alike(c, read, alpha)).OrderBy(Apart).Select(c => (Vector4?)c).FirstOrDefault();
    }

    private static float[] Coordinates(ImportedMesh mesh, int set, float[]? stored, int[][] sources)
    {
        float[] values = new float[mesh.VertexCount * 2];
        Vector2[]? read = set < mesh.Uvs.Length ? mesh.Uvs[set] : null;
        for (int v = 0; v < mesh.VertexCount; v++)
        {
            Vector2 at = mesh.Uvs.Length > 0 && v < mesh.Uvs[0].Length ? mesh.Uvs[0][v] : default;
            if (read is not null && v < read.Length) at = read[v];
            else if (stored is not null && v < sources.Length && sources[v].Length > 0) at = new Vector2(stored[sources[v][0] * 2], stored[sources[v][0] * 2 + 1]);
            at.CopyTo(values, v * 2);
        }

        return values;
    }
}
