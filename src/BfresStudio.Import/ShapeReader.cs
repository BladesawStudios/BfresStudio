using System.Buffers.Binary;
using System.Numerics;
using BfresSharp.Gx2;
using BfresSharp.Model;
using BfresSharp.Model.Geometry;
using BfresSharp.Switch.Clusters;
using OwlRenderingSharp.Content.Geometry;

namespace BfresStudio.Import;

/// <summary>Reads a shape of a BFRES model into <see cref="ShapeData"/>, posed in the bind pose.</summary>
/// <remarks>
/// Vertex attributes are decoded with the content library's <see cref="VertexDecoder"/>, so every format the game's models use reads the same here as it does in the renderer. A shape draws its first mesh
/// (the highest level of detail) as triangle lists, and a clustered one what its block unpacks to. A shape with no bone binding (skin count 0) is moved by its own bone's world matrix, a rigidly skinned one
/// (count 1) by the bone each vertex names, and a smoothly skinned one (two or more) is already in model space. Normals are rotated by the same matrix.
/// </remarks>
internal static class ShapeReader
{
    internal static ShapeData Shape(ResModel model, Shape shape, Matrix4x4[] world)
    {
        if (shape.VertexBufferIndex >= model.VertexBuffers.Count) throw new InvalidDataException($"Shape {shape.Name} uses vertex buffer {shape.VertexBufferIndex} of {model.VertexBuffers.Count}.");
        VertexBuffer buffer = model.VertexBuffers[shape.VertexBufferIndex];
        Mesh? full = shape.Meshes.FirstOrDefault();
        // A clustered shape's own buffer is empty; its vertices and triangles are in its block.
        if (shape.Cluster is { } cluster) (buffer, full) = ClusterBuffers.Unpack(cluster);
        int count = (int)buffer.VertexCount;
        var positions = new float[count * 3];
        var normals = new float[count * 3];
        var uvs = new float[count * 2];
        Attribute? tangentAttr = Find(buffer, "_t0");
        List<VertexChannel> channels = ChannelStreams.Read(buffer, count);
        float[]? tangents = tangentAttr is null ? null : new float[count * 3];
        Attribute? position = Find(buffer, "_p0"), normal = Find(buffer, "_n0"), uv = Find(buffer, "_u0"), index = Find(buffer, "_i0");
        Span<uint> words = stackalloc uint[4];
        Matrix4x4 own = shape.BoneIndex < world.Length ? world[shape.BoneIndex] : Matrix4x4.Identity;
        for (int v = 0; v < count; v++)
        {
            if (position is { } p) { p.Read(v, words); Store(positions, v, 3, words); }
            if (normal is { } n) { n.Read(v, words); Store(normals, v, 3, words); }
            if (uv is { } u) { u.Read(v, words); Store(uvs, v, 2, words); }
            if (tangentAttr is { } t) { t.Read(v, words); Store(tangents!, v, 3, words); }
            if (shape.VertexSkinCount > 1) continue;
            Matrix4x4 matrix = own;
            if (shape.VertexSkinCount == 1)
            {
                // A rigid shape rides one bone of its skin list; a file that gives each vertex an index names it there, otherwise it is the list's first.
                int slot = -1;
                if (index is { } i)
                {
                    i.Read(v, words);
                    slot = (int)words[0];
                }

                matrix = SkinReader.RigidMatrix(model.Skeleton, shape, slot, world) ?? own;
            }

            Vector3 moved = Vector3.Transform(new Vector3(positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]), matrix);
            Vector3 turned = Vector3.TransformNormal(new Vector3(normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]), matrix);
            if (turned != Vector3.Zero) turned = Vector3.Normalize(turned);
            (positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]) = (moved.X, moved.Y, moved.Z);
            (normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]) = (turned.X, turned.Y, turned.Z);
            if (tangents is not null)
            {
                Vector3 tan = Vector3.TransformNormal(new Vector3(tangents[v * 3], tangents[v * 3 + 1], tangents[v * 3 + 2]), matrix);
                if (tan != Vector3.Zero) tan = Vector3.Normalize(tan);
                (tangents[v * 3], tangents[v * 3 + 1], tangents[v * 3 + 2]) = (tan.X, tan.Y, tan.Z);
            }
        }

        uint[] indices = full is null ? [] : Indices(full, count);
        (Vector3 min, Vector3 max) = Bounds(positions, indices);
        return new ShapeData(shape.Name, shape.MaterialIndex, positions, normals, uvs, indices, min, max, [.. buffer.Attributes.Keys], SkinReader.Skin(model, shape, buffer, count, index, Find(buffer, "_w0")), shape.VertexSkinCount, channels.Find(c => c.Name == "_u1")?.Values, tangents, shape.BoneIndex < model.Skeleton.Bones.Count ? shape.BoneIndex : -1, Levels(shape), channels);
    }

    // Each further level's triangles as a share of the full level's.
    private static float[]? Levels(Shape shape)
    {
        long[] sizes = shape.Cluster is { } cluster ? [.. cluster.Offsets.Select(triangles => (long)triangles)] : [.. shape.Meshes.Select(m => (long)m.IndexCount)];
        return sizes.Length > 1 && sizes[0] > 0 ? [.. sizes.Skip(1).Select(size => (float)size / sizes[0])] : null;
    }

    internal static void Store(float[] target, int vertex, int count, ReadOnlySpan<uint> words)
    {
        for (int c = 0; c < count; c++)
        {
            float value = BitConverter.UInt32BitsToSingle(words[c]);
            target[vertex * count + c] = float.IsFinite(value) ? value : 0f;
        }
    }

    // The triangles of one level of detail.
    internal static uint[] Indices(Mesh mesh, int vertexCount)
    {
        if (mesh.PrimitiveType != GX2PrimitiveType.Triangles) return [];
        ReadOnlySpan<byte> data = mesh.IndexData.Span;
        int size = mesh.IndexSize, count = data.Length / size / 3 * 3;
        var kept = new List<uint>(count);
        for (int t = 0; t < count; t += 3)
        {
            uint a = Index(data, size, t, mesh.FirstVertex), b = Index(data, size, t + 1, mesh.FirstVertex), c = Index(data, size, t + 2, mesh.FirstVertex);
            // A triangle that names a vertex the buffer lacks would read outside it on the GPU, so the file's broken triangles are dropped.
            if (a < vertexCount && b < vertexCount && c < vertexCount) kept.AddRange([a, b, c]);
        }

        return [.. kept];
    }

    private static uint Index(ReadOnlySpan<byte> data, int size, int i, uint first) => first + size switch
    {
        1 => data[i],
        2 => BinaryPrimitives.ReadUInt16LittleEndian(data[(i * 2)..]),
        _ => BinaryPrimitives.ReadUInt32LittleEndian(data[(i * 4)..]),
    };

    private static (Vector3, Vector3) Bounds(float[] positions, uint[] indices)
    {
        if (indices.Length == 0) return (Vector3.Zero, Vector3.Zero);
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (uint i in indices)
        {
            Vector3 p = new(positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2]);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        return (min, max);
    }

    internal static Attribute? Find(VertexBuffer buffer, string name)
    {
        if (!buffer.Attributes.TryGetValue(name, out VertexAttrib? attrib) || attrib.BufferIndex >= buffer.Streams.Count) return null;
        VertexStream stream = buffer.Streams[attrib.BufferIndex];
        try { return new Attribute(VertexFormat.FromWord((uint)attrib.Format), stream.Data, stream.Stride, attrib.Offset); }
        catch (BfShaderSharp.Errors.BfShaderUnsupportedException) { return null; }
    }

    internal readonly record struct Attribute(VertexFormat Format, ReadOnlyMemory<byte> Data, int Stride, int Offset)
    {
        public void Read(int vertex, Span<uint> words)
        {
            int start = vertex * Stride + Offset;
            if (start < 0 || start + Format.ByteSize > Data.Length) { words.Clear(); return; }
            VertexDecoder.Decode(Format, Data.Span[start..], words);
        }
    }
}
