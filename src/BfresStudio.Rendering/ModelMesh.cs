using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>The geometry of a document's shapes on the card: one vertex buffer and one index buffer holding them one after another.</summary>
/// <remarks>
/// A vertex is a position, a normal, a uv, a second uv and a tangent, side by side, at attribute locations 0 to 4; a shape with one set of uvs has it twice, and one without tangents gets +X. A shape's indices follow those of the shapes given before it and point at its own vertices.
/// It owns its buffers and is used from the GL thread only.
/// </remarks>
internal sealed unsafe class ModelMesh : IDisposable
{
    // The floats of one vertex.
    private const int Stride = 13;

    private readonly GL _gl;
    private readonly uint _vao, _vbo, _ebo;

    public ModelMesh(GL gl, IReadOnlyList<ShapeData> shapes)
    {
        _gl = gl;
        float[] vertices = new float[shapes.Sum(s => s.VertexCount) * Stride];
        uint[] indices = new uint[shapes.Sum(s => s.Indices.Length)];
        int vertex = 0, index = 0;
        foreach (ShapeData shape in shapes)
        {
            Interleave(shape, vertices.AsSpan(vertex * Stride));
            for (int i = 0; i < shape.Indices.Length; i++) indices[index + i] = shape.Indices[i] + (uint)vertex;
            vertex += shape.VertexCount;
            index += shape.Indices.Length;
        }

        _vao = gl.GenVertexArray();
        _vbo = gl.GenBuffer();
        _ebo = gl.GenBuffer();
        gl.BindVertexArray(_vao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        gl.BufferData<float>(BufferTargetARB.ArrayBuffer, vertices, BufferUsageARB.StaticDraw);
        gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ebo);
        gl.BufferData<uint>(BufferTargetARB.ElementArrayBuffer, indices, BufferUsageARB.StaticDraw);
        Attribute(0, 3, 0);
        Attribute(1, 3, 3);
        Attribute(2, 2, 6);
        Attribute(3, 2, 8);
        Attribute(4, 3, 10);
        gl.BindVertexArray(0);
    }

    public void Bind() => _gl.BindVertexArray(_vao);

    public void Dispose()
    {
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteBuffer(_ebo);
    }

    private void Attribute(uint location, int size, int first)
    {
        _gl.EnableVertexAttribArray(location);
        _gl.VertexAttribPointer(location, size, VertexAttribPointerType.Float, false, Stride * sizeof(float), (void*)(first * sizeof(float)));
    }

    private static void Interleave(ShapeData shape, Span<float> into)
    {
        for (int v = 0; v < shape.VertexCount; v++)
        {
            Span<float> one = into.Slice(v * Stride, Stride);
            shape.Positions.AsSpan(v * 3, 3).CopyTo(one);
            shape.Normals.AsSpan(v * 3, 3).CopyTo(one[3..]);
            shape.Uvs.AsSpan(v * 2, 2).CopyTo(one[6..]);
            (shape.Uvs1 ?? shape.Uvs).AsSpan(v * 2, 2).CopyTo(one[8..]);
            if (shape.Tangents is { } tangents) tangents.AsSpan(v * 3, 3).CopyTo(one[10..]);
            else (one[10], one[11], one[12]) = (1f, 0f, 0f);
        }
    }
}
