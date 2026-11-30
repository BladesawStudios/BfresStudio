using System.Buffers.Binary;
using BfresSharp.Gx2;
using BfresSharp.Model.Geometry;

namespace BfresStudio.Import;

/// <summary>The levels of detail of an object being added: which of its vertices each level holds and the triangles it draws from them.</summary>
/// <remarks>
/// The first level is the object, and each further one is the level before it with fewer triangles. As in the games' own files every level has vertices of its own, one level's after another's, which
/// <see cref="Vertices"/> lists by the object's vertex each is a copy of, and its triangles count from the first of them. A vertex no triangle names is in no level.
/// </remarks>
internal sealed class ShapeLevels
{
    private readonly List<(int First, int Count, uint[] Indices)> _levels = [];
    private readonly List<int> _vertices = [];

    private ShapeLevels() { }

    public IReadOnlyList<int> Vertices => _vertices;

    public int Count => _levels.Count;

    public static ShapeLevels Of(NewShape source)
    {
        ShapeLevels made = new();
        SurfaceVertices surface = new(source.Positions, source.Normals, source.Uvs, source.Skin);
        uint[] triangles = source.Indices;
        made.Add(triangles);
        foreach (float share in source.Levels ?? [])
        {
            int wanted = Math.Max((int)MathF.Round(share * (source.Indices.Length / 3)), 1);
            if (wanted < triangles.Length / 3) triangles = MeshSimplifier.Reduce(surface, triangles, wanted);
            made.Add(triangles);
        }

        return made;
    }

    // The vertices of a level, by the object's.
    public IEnumerable<int> Of(int level) => _vertices.Skip(_levels[level].First).Take(_levels[level].Count);

    // Lays the buffer's streams out level by level; they come holding one row for each of the object's vertices.
    public void Arrange(VertexBuffer buffer)
    {
        foreach (VertexStream stream in buffer.Streams)
        {
            byte[] rows = new byte[_vertices.Count * stream.Stride];
            for (int i = 0; i < _vertices.Count; i++) stream.Data.Span.Slice(_vertices[i] * stream.Stride, stream.Stride).CopyTo(rows.AsSpan(i * stream.Stride));
            stream.Data = rows;
        }
    }

    public Mesh Mesh(int level)
    {
        (int first, int count, uint[] indices) = _levels[level];
        bool wide = count > ushort.MaxValue;
        byte[] data = new byte[indices.Length * (wide ? 4 : 2)];
        for (int i = 0; i < indices.Length; i++)
        {
            if (wide) BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(i * 4), indices[i]);
            else BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i * 2), (ushort)indices[i]);
        }

        return new Mesh
        {
            PrimitiveType = GX2PrimitiveType.Triangles, IndexFormat = wide ? IndexFormat.UInt32 : IndexFormat.UInt16, FirstVertex = (uint)first, IndexData = data,
            SubMeshes = [new SubMesh(0, (uint)indices.Length)],
        };
    }

    private void Add(uint[] triangles)
    {
        int[] used = [.. triangles.Select(i => (int)i).Distinct().Order()];
        Dictionary<int, uint> place = [];
        for (int i = 0; i < used.Length; i++) place[used[i]] = (uint)i;
        _levels.Add((_vertices.Count, used.Length, [.. triangles.Select(i => place[(int)i])]));
        _vertices.AddRange(used);
    }
}
