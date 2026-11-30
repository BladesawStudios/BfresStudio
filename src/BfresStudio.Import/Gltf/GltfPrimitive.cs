using System.Numerics;
using System.Text.Json.Nodes;

namespace BfresStudio.Import;

/// <summary>One run of triangles of a glTF mesh as the file holds it, with only the vertices its triangles use.</summary>
/// <remarks>
/// Strips and fans are cut into triangles. <see cref="Pulls"/> gives, for each vertex of a skinned run, the places in a skin's list of joints that pull on it and by how much, and is null where the
/// run has no weights. A run whose triangles or attributes do not fit its vertices throws <see cref="InvalidDataException"/>.
/// </remarks>
internal sealed record GltfPrimitive(Vector3[] Positions, Vector3[]? Normals, Vector2[][] Uvs, ColorSet[] Colors, uint[] Indices, List<(int Joint, float Weight)>[]? Pulls)
{
    private const int Triangles = 4, Strip = 5, Fan = 6;

    // Null for a run of points or lines, and for one with nothing to draw.
    public static GltfPrimitive? Read(GltfFile file, JsonObject primitive)
    {
        int mode = primitive["mode"]?.GetValue<int>() ?? Triangles;
        if (mode is not (Triangles or Strip or Fan) || primitive["attributes"] is not JsonObject attributes || attributes["POSITION"] is not { } position) return null;
        float[] points = file.Floats(position.GetValue<int>());
        int count = points.Length / 3;
        int[] corners = primitive["indices"] is { } indices ? [.. file.Floats(indices.GetValue<int>()).Select(i => (int)i)] : [.. Enumerable.Range(0, count)];
        if (corners.Any(c => (uint)c >= (uint)count)) throw new InvalidDataException("A triangle of the file names a vertex it does not have.");
        int[] triangles = Cut(corners, mode);
        if (triangles.Length == 0) return null;

        // The vertices the triangles use, in the order the file has them, and where each of them went.
        int[] used = [.. triangles.Distinct().Order()];
        int[] place = new int[count];
        for (int i = 0; i < used.Length; i++) place[used[i]] = i;

        // An attribute's numbers for the vertices kept, or null where the run does not have it.
        float[][]? Attribute(string name, params int[] widths)
        {
            if (attributes[name] is not { } accessor) return null;
            float[] values = file.Floats(accessor.GetValue<int>());
            int width = widths.FirstOrDefault(w => values.Length == count * w);
            if (width == 0) throw new InvalidDataException($"The file's {name} does not give every vertex a value.");
            return [.. used.Select(v => values[(v * width)..((v + 1) * width)])];
        }

        Vector3[] positions = [.. used.Select(v => new Vector3(points[v * 3], points[v * 3 + 1], points[v * 3 + 2]))];
        Vector3[]? normals = Attribute("NORMAL", 3)?.Select(v => new Vector3(v[0], v[1], v[2])).ToArray();
        // How many numbered attributes of a kind the run has, which are numbered from 0 up.
        int Sets(string kind)
        {
            int sets = 0;
            while (attributes[$"{kind}_{sets}"] is not null) sets++;
            return sets;
        }

        Vector2[][] uvs = [.. Enumerable.Range(0, Sets("TEXCOORD")).Select(s => Attribute($"TEXCOORD_{s}", 2)!.Select(v => new Vector2(v[0], v[1])).ToArray())];
        ColorSet[] colors = [.. Enumerable.Range(0, Sets("COLOR")).Select(s =>
        {
            float[][] values = Attribute($"COLOR_{s}", 4, 3)!;
            return new ColorSet([.. values.Select(v => new Vector4(v[0], v[1], v[2], v.Length > 3 ? v[3] : 1f))], values.Length > 0 && values[0].Length > 3);
        })];

        List<(int, float)>[]? pulls = null;
        for (int set = 0; Attribute($"JOINTS_{set}", 4) is { } joints && Attribute($"WEIGHTS_{set}", 4) is { } weights; set++)
        {
            pulls ??= [.. used.Select(_ => new List<(int, float)>())];
            for (int v = 0; v < used.Length; v++)
                for (int k = 0; k < 4; k++)
                    if (weights[v][k] > 0f) pulls[v].Add(((int)joints[v][k], weights[v][k]));
        }

        return new GltfPrimitive(positions, normals, uvs, colors, [.. triangles.Select(c => (uint)place[c])], pulls);
    }

    private static int[] Cut(int[] corners, int mode)
    {
        if (mode == Triangles) return corners[..(corners.Length / 3 * 3)];
        List<int> triangles = [];
        for (int i = 0; i + 2 < corners.Length; i++)
        {
            // A strip turns every second triangle over, so its first two corners change places to keep the front.
            (int a, int b, int c) = mode == Fan ? (corners[0], corners[i + 1], corners[i + 2]) : i % 2 == 0 ? (corners[i], corners[i + 1], corners[i + 2]) : (corners[i + 1], corners[i], corners[i + 2]);
            if (a != b && b != c && a != c) triangles.AddRange([a, b, c]);
        }

        return [.. triangles];
    }
}
