using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>The geometry of a document's shapes on the card: a vertex buffer, a buffer of what bones pull on each vertex and an index buffer, each holding the shapes one after another.</summary>
/// <remarks>
/// A vertex is a position, a normal, a uv, a second uv and a tangent, side by side, at attribute locations 0 to 4; a shape with one set of uvs has it twice, and one without tangents gets +X. Locations 5 and 6 are the four matrices of the <see cref="SkinPalette"/> a vertex is moved by and
/// their weights, which add up to one; a vertex no bone pulls on takes the palette's first, which moves nothing. A shape's indices follow those of the shapes given before it and point at its own vertices.
/// It owns its buffers and is used from the GL thread only.
/// </remarks>
internal sealed unsafe class ModelMesh : IDisposable
{
    // The floats of one vertex.
    private const int Stride = 13;

    private readonly GL _gl;
    private readonly uint _vao, _vbo, _ebo, _bones, _weights;

    // Each shape with where its model's bones are in the palette.
    public ModelMesh(GL gl, IReadOnlyList<(ShapeData Shape, (int First, int Count) Bones)> skinned)
    {
        _gl = gl;
        ShapeData[] shapes = [.. skinned.Select(s => s.Shape)];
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
        (_bones, _weights) = Skin(skinned);
        gl.BindVertexArray(0);
    }

    public void Bind() => _gl.BindVertexArray(_vao);

    public void Dispose()
    {
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteBuffer(_ebo);
        _gl.DeleteBuffer(_bones);
        _gl.DeleteBuffer(_weights);
    }

    private void Attribute(uint location, int size, int first)
    {
        _gl.EnableVertexAttribArray(location);
        _gl.VertexAttribPointer(location, size, VertexAttribPointerType.Float, false, Stride * sizeof(float), (void*)(first * sizeof(float)));
    }

    // The vertex array being set up is bound.
    private (uint Bones, uint Weights) Skin(IReadOnlyList<(ShapeData Shape, (int First, int Count) Bones)> shapes)
    {
        int total = shapes.Sum(s => s.Shape.VertexCount);
        uint[] bones = new uint[total * 4];
        float[] weights = new float[total * 4];
        int vertex = 0;
        foreach (var (shape, own) in shapes)
        {
            for (int v = 0; v < shape.VertexCount; v++) Pull(shape.Skin, v, own, bones.AsSpan((vertex + v) * 4, 4), weights.AsSpan((vertex + v) * 4, 4));
            vertex += shape.VertexCount;
        }

        uint boneBuffer = _gl.GenBuffer(), weightBuffer = _gl.GenBuffer();
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, boneBuffer);
        _gl.BufferData<uint>(BufferTargetARB.ArrayBuffer, bones, BufferUsageARB.StaticDraw);
        _gl.EnableVertexAttribArray(5);
        _gl.VertexAttribIPointer(5, 4, VertexAttribIType.UnsignedInt, 4 * sizeof(uint), (void*)0);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, weightBuffer);
        _gl.BufferData<float>(BufferTargetARB.ArrayBuffer, weights, BufferUsageARB.StaticDraw);
        _gl.EnableVertexAttribArray(6);
        _gl.VertexAttribPointer(6, 4, VertexAttribPointerType.Float, false, 4 * sizeof(float), (void*)0);
        return (boneBuffer, weightBuffer);
    }

    private static void Pull(SkinData? skin, int vertex, (int First, int Count) own, Span<uint> bones, Span<float> weights)
    {
        float total = 0f;
        for (int k = 0; skin is not null && k < Math.Min(skin.Influences, 4); k++)
        {
            int bone = skin.Bones[vertex * skin.Influences + k];
            float weight = skin.Weights[vertex * skin.Influences + k];
            if (weight <= 0f || (uint)bone >= (uint)own.Count) continue;
            (bones[k], weights[k]) = ((uint)(own.First + bone), weight);
            total += weight;
        }

        if (total <= 0f) (bones[0], weights[0], total) = (0u, 1f, 1f);
        for (int k = 0; k < 4; k++) weights[k] /= total;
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
