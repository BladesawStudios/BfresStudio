using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>The surfaces the camera sees, pixel by pixel: where each is, and which way it faces.</summary>
/// <remarks><see cref="Positions"/> holds a point with 1 beside it and <see cref="Normals"/> the direction turned to the camera. Both are zero where nothing is seen.</remarks>
internal readonly record struct SeenSurfaces(uint Positions, uint Normals, int Width, int Height);

/// <summary>Draws the <see cref="SeenSurfaces"/> of the pieces it is given.</summary>
/// <remarks>The mesh of the pieces must be bound. <see cref="Draw"/> leaves its own framebuffer bound and the first texture unit active. It is used from the GL thread only.</remarks>
internal sealed class SeenPass(GL gl) : IDisposable
{
    private ShaderProgram? _program;
    private PictureTarget? _target;

    public SeenSurfaces Draw(IReadOnlyList<ShadowCaster> pieces, in Matrix4x4 viewProjection, Vector3 eye, int width, int height)
    {
        _program ??= new ShaderProgram(gl, "seen", ModelPass.Vertex, ShaderSource.Fragment(ShaderSource.Read("Seen.frag")));
        if (_target is null || _target.Width != width || _target.Height != height)
        {
            _target?.Dispose();
            _target = new PictureTarget(gl, "seen surfaces", width, height, depth: true, InternalFormat.Rgba32f, InternalFormat.Rgba16f);
        }

        _target.Bind();
        Span<float> nothing = stackalloc float[4];
        gl.ClearBuffer(BufferKind.Color, 0, nothing);
        gl.ClearBuffer(BufferKind.Color, 1, nothing);
        gl.ClearDepth(1.0);
        gl.Clear(ClearBufferMask.DepthBufferBit);
        _program.Use();
        _program.Set("viewProjection", viewProjection);
        _program.Set("eye", eye);
        ShadowCaster.Draw(gl, _program, pieces);
        return new SeenSurfaces(_target.Texture(0), _target.Texture(1), width, height);
    }

    public void Dispose()
    {
        _program?.Dispose();
        _program = null;
        _target?.Dispose();
        _target = null;
    }
}
