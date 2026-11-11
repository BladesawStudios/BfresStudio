using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>The common part of a pass that fills the view with one triangle: its vertex array, its program and the camera uniforms every such pass takes.</summary>
/// <remarks>
/// The vertex shader every derived pass uses is <see cref="Vertex"/>: it covers the screen from the vertex index alone and hands the fragment shader the world position of the
/// near and far plane under each pixel, so a pass can intersect the view ray with the floor. It reads <c>inverseViewProjection</c>, which <see cref="Bind"/> sets.
/// </remarks>
public abstract class FullscreenPass : IDisposable
{
    protected const string Vertex = """
        #version 430 core
        uniform mat4 inverseViewProjection;
        out vec3 nearPoint;
        out vec3 farPoint;
        out vec2 uv;
        vec3 unproject(vec2 xy, float z)
        {
            vec4 p = inverseViewProjection * vec4(xy, z, 1.0);
            return p.xyz / p.w;
        }
        void main()
        {
            vec2 xy = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2) * 2.0 - 1.0;
            uv = xy * 0.5 + 0.5;
            nearPoint = unproject(xy, -1.0);
            farPoint = unproject(xy, 1.0);
            gl_Position = vec4(xy, 0.0, 1.0);
        }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _program;
    private readonly uint _vertexArray;

    protected FullscreenPass(GL gl, string name, string fragment)
    {
        _gl = gl;
        _program = new ShaderProgram(gl, name, Vertex, fragment);
        _vertexArray = gl.GenVertexArray();
    }

    protected ShaderProgram Program => _program;

    protected void Bind(in Matrix4x4 viewProjection)
    {
        _program.Use();
        Matrix4x4.Invert(viewProjection, out Matrix4x4 inverse);
        _program.Set("inverseViewProjection", inverse);
        _program.Set("viewProjection", viewProjection);
    }

    protected void DrawTriangle()
    {
        _gl.BindVertexArray(_vertexArray);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
    }

    public virtual void Dispose()
    {
        _program.Dispose();
        _gl.DeleteVertexArray(_vertexArray);
    }
}
