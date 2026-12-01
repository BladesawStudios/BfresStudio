using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>The geometry of a document's shapes on the card: a vertex buffer, a buffer of what bones pull on each vertex and an index buffer, each holding the shapes one after another.</summary>
/// <remarks>
/// Locations 0 to 4 are position, normal, two uvs and tangent (+X when missing); 5 and 6 are <see cref="SkinPalette"/> matrices and weights, with unskinned vertices on the identity first entry; 7 is the
/// third and fourth uvs. Shapes pack one after another. GL thread only.
/// </remarks>
internal sealed unsafe class ModelMesh : IDisposable
{
    private const int Stride = 17;

    private readonly GL _gl;
    private readonly uint _vao, _vbo, _ebo, _bones, _weights;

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
        Attribute(7, 4, 13);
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

    private static float[] Later(ShapeData shape, string name) => shape.Channels?.FirstOrDefault(c => c.Name == name)?.Values ?? shape.Uvs;

    private static void Interleave(ShapeData shape, Span<float> into)
    {
        float[] third = Later(shape, "_u2"), fourth = Later(shape, "_u3");
        for (int v = 0; v < shape.VertexCount; v++)
        {
            Span<float> one = into.Slice(v * Stride, Stride);
            shape.Positions.AsSpan(v * 3, 3).CopyTo(one);
            shape.Normals.AsSpan(v * 3, 3).CopyTo(one[3..]);
            shape.Uvs.AsSpan(v * 2, 2).CopyTo(one[6..]);
            (shape.Uvs1 ?? shape.Uvs).AsSpan(v * 2, 2).CopyTo(one[8..]);
            if (shape.Tangents is { } tangents) tangents.AsSpan(v * 3, 3).CopyTo(one[10..]);
            else (one[10], one[11], one[12]) = (1f, 0f, 0f);
            third.AsSpan(v * 2, 2).CopyTo(one[13..]);
            fourth.AsSpan(v * 2, 2).CopyTo(one[15..]);
        }
    }
}
