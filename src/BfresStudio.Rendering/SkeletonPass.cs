using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws the skeleton of the opened model as a wireframe: each bone is an octahedron from its parent's joint to its own, the shape Blender draws, as lines over everything.</summary>
/// <remarks>
/// <see cref="Load"/> builds the line list once for every model of a document; a frame is one draw call. The bones are drawn without a depth test so they show through the surface, in a
/// blue the shaded and clay models do not use. A root bone has no parent to span, so it shows only through its children.
/// </remarks>
public sealed unsafe class SkeletonPass : IDisposable
{
    private const string Vertex = """
        #version 430 core
        layout(location = 0) in vec3 position;
        uniform mat4 viewProjection;
        void main() { gl_Position = viewProjection * vec4(position, 1.0); }
        """;

    private const string Fragment = """
        #version 430 core
        uniform vec4 tint;
        out vec4 color;
        void main() { color = tint; }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _program;
    private uint _vao, _vbo;
    private int _vertices;

    public SkeletonPass(GL gl)
    {
        _gl = gl;
        _program = new ShaderProgram(gl, "skeleton", Vertex, Fragment);
    }

    public void Load(ModelDocument? document)
    {
        Release();
        if (document is null) return;
        List<float> lines = [];
        foreach (ModelData model in document.Models)
            for (int i = 0; i < model.Skeleton.Count; i++)
            {
                BoneData bone = model.Skeleton[i];
                if (bone.Parent < 0 || bone.Parent >= model.Skeleton.Count || bone.Parent == i) continue;
                Octahedron(lines, model.Skeleton[bone.Parent].Head, bone.Head);
            }

        if (lines.Count == 0) return;
        _vertices = lines.Count / 3;
        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        _gl.BufferData<float>(BufferTargetARB.ArrayBuffer, [.. lines], BufferUsageARB.StaticDraw);
        _gl.EnableVertexAttribArray(0);
        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), (void*)0);
        _gl.BindVertexArray(0);
    }

    public void Draw(in Matrix4x4 viewProjection, ViewportSettings settings)
    {
        if (!settings.ShowSkeleton || _vertices == 0) return;
        _program.Use();
        _program.Set("viewProjection", viewProjection);
        _program.Set("tint", new Vector4(0.42f, 0.82f, 1f, 0.95f));
        _gl.Disable(EnableCap.DepthTest);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(PrimitiveType.Lines, 0, (uint)_vertices);
        _gl.BindVertexArray(0);
        _gl.Disable(EnableCap.Blend);
        _gl.Enable(EnableCap.DepthTest);
    }

    public void Dispose()
    {
        Release();
        _program.Dispose();
    }

    // The twelve edges of a bone: the tail to each corner of a square near the head, the head to each corner, and the square itself.
    private static void Octahedron(List<float> lines, Vector3 head, Vector3 tail)
    {
        Vector3 axis = tail - head;
        float length = axis.Length();
        if (length < 1e-6f) return;
        axis /= length;
        Vector3 reference = MathF.Abs(axis.Y) < 0.95f ? Vector3.UnitY : Vector3.UnitX;
        Vector3 a = Vector3.Normalize(Vector3.Cross(axis, reference)), b = Vector3.Cross(axis, a);
        float radius = length * 0.1f;
        Vector3 waist = head + axis * length * 0.15f;
        Vector3[] corners = [waist + a * radius, waist + b * radius, waist - a * radius, waist - b * radius];
        for (int i = 0; i < 4; i++)
        {
            Line(lines, head, corners[i]);
            Line(lines, corners[i], tail);
            Line(lines, corners[i], corners[(i + 1) % 4]);
        }
    }

    private static void Line(List<float> lines, Vector3 from, Vector3 to)
    {
        lines.AddRange([from.X, from.Y, from.Z, to.X, to.Y, to.Z]);
    }

    private void Release()
    {
        if (_vao != 0) _gl.DeleteVertexArray(_vao);
        if (_vbo != 0) _gl.DeleteBuffer(_vbo);
        _vao = _vbo = 0;
        _vertices = 0;
    }
}
