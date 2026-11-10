using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Fills the viewport with a vertical gradient from a top colour to a bottom colour.</summary>
/// <remarks>It writes no depth and ignores the depth test, so it is drawn first and everything else lands on top of it. The colours are linear sRGB-agnostic display values.</remarks>
public sealed class BackgroundPass : FullscreenPass
{
    public static readonly Vector3 Top = new(0.165f, 0.165f, 0.173f), Bottom = new(0.098f, 0.098f, 0.102f);

    private const string Fragment = """
        #version 430 core
        in vec2 uv;
        uniform vec3 topColor;
        uniform vec3 bottomColor;
        out vec4 color;
        void main()
        {
            color = vec4(mix(bottomColor, topColor, uv.y), 1.0);
        }
        """;

    private readonly GL _gl;

    public BackgroundPass(GL gl) : base(gl, "viewport background", Fragment) => _gl = gl;

    public void Draw()
    {
        Bind(Matrix4x4.Identity);
        Program.Set("topColor", Top);
        Program.Set("bottomColor", Bottom);
        _gl.Disable(EnableCap.DepthTest);
        _gl.DepthMask(false);
        DrawTriangle();
        _gl.DepthMask(true);
    }
}
