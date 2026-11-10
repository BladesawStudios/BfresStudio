using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws the opened model's shapes as lit grey clay, with the selected shape tinted.</summary>
/// <remarks>
/// <see cref="Load"/> uploads every shape of every model of a document as one interleaved vertex buffer (position, normal, uv) and one index buffer, and drops what was uploaded before.
/// Shading is a headlight with a sky-and-ground ambient term, so the form reads from any side without a light rig; faces are drawn from both sides since the importer does not
/// know a file's winding. No material textures are used yet.
/// </remarks>
public sealed unsafe class ModelPass : IDisposable
{
    private const string Vertex = """
        #version 430 core
        layout(location = 0) in vec3 position;
        layout(location = 1) in vec3 normal;
        uniform mat4 viewProjection;
        out vec3 worldNormal;
        out vec3 worldPosition;
        void main()
        {
            worldNormal = normal;
            worldPosition = position;
            gl_Position = viewProjection * vec4(position, 1.0);
        }
        """;

    private const string Fragment = """
        #version 430 core
        in vec3 worldNormal;
        in vec3 worldPosition;
        uniform vec3 eye;
        uniform vec3 tint;
        uniform float tintAmount;
        out vec4 color;
        void main()
        {
            vec3 n = normalize(worldNormal);
            vec3 toEye = normalize(eye - worldPosition);
            if (dot(n, toEye) < 0.0) n = -n;
            float headlight = max(dot(n, toEye), 0.0);
            float sky = n.y * 0.5 + 0.5;
            vec3 ambient = mix(vec3(0.16, 0.15, 0.15), vec3(0.34, 0.35, 0.37), sky);
            vec3 clay = vec3(0.70, 0.69, 0.67);
            vec3 lit = clay * (ambient + headlight * 0.62);
            color = vec4(mix(lit, tint * (0.35 + headlight * 0.75), tintAmount), 1.0);
        }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _program;
    private readonly List<Piece> _pieces = [];
    private uint _vao, _vbo, _ebo;

    public ModelPass(GL gl)
    {
        _gl = gl;
        _program = new ShaderProgram(gl, "model", Vertex, Fragment);
    }

    private readonly record struct Piece(int Model, int Shape, int FirstIndex, int IndexCount);

    public void Load(ModelDocument? document)
    {
        Release();
        _pieces.Clear();
        if (document is null) return;
        var vertices = new List<float>();
        var indices = new List<uint>();
        for (int m = 0; m < document.Models.Count; m++)
            for (int s = 0; s < document.Models[m].Shapes.Count; s++)
            {
                ShapeData shape = document.Models[m].Shapes[s];
                if (shape.Indices.Length == 0) continue;
                uint baseVertex = (uint)(vertices.Count / 8);
                for (int v = 0; v < shape.VertexCount; v++)
                {
                    vertices.AddRange(shape.Positions.AsSpan(v * 3, 3).ToArray());
                    vertices.AddRange(shape.Normals.AsSpan(v * 3, 3).ToArray());
                    vertices.AddRange([shape.Uvs[v * 2], shape.Uvs[v * 2 + 1]]);
                }

                _pieces.Add(new Piece(m, s, indices.Count, shape.Indices.Length));
                indices.AddRange(shape.Indices.Select(i => i + baseVertex));
            }

        if (_pieces.Count == 0) return;
        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();
        _ebo = _gl.GenBuffer();
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        _gl.BufferData<float>(BufferTargetARB.ArrayBuffer, [.. vertices], BufferUsageARB.StaticDraw);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ebo);
        _gl.BufferData<uint>(BufferTargetARB.ElementArrayBuffer, [.. indices], BufferUsageARB.StaticDraw);
        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 8 * sizeof(float), (void*)0);
        _gl.EnableVertexAttribArray(1);
        _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 8 * sizeof(float), (void*)(3 * sizeof(float)));
        _gl.EnableVertexAttribArray(2);
        _gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, 8 * sizeof(float), (void*)(6 * sizeof(float)));
        _gl.BindVertexArray(0);
    }

    public void Draw(in Matrix4x4 viewProjection, Vector3 eye, ShapeSelection? selected, Vector3 selectionColor)
    {
        if (_pieces.Count == 0) return;
        _program.Use();
        _program.Set("viewProjection", viewProjection);
        _program.Set("eye", eye);
        _program.Set("tint", selectionColor);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);
        _gl.DepthMask(true);
        _gl.Disable(EnableCap.CullFace);
        _gl.BindVertexArray(_vao);
        foreach (Piece piece in _pieces)
        {
            _program.Set("tintAmount", selected is { } s && s.Model == piece.Model && s.Shape == piece.Shape ? 0.55f : 0f);
            _gl.DrawElements(PrimitiveType.Triangles, (uint)piece.IndexCount, DrawElementsType.UnsignedInt, (void*)(piece.FirstIndex * sizeof(uint)));
        }

        _gl.BindVertexArray(0);
    }

    public void Dispose()
    {
        Release();
        _program.Dispose();
    }

    private void Release()
    {
        if (_vao == 0) return;
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteBuffer(_ebo);
        _vao = _vbo = _ebo = 0;
    }
}
