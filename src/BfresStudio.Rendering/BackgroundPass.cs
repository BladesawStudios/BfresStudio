using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Fills the viewport with a vertical gradient from a top colour to a bottom colour.</summary>
/// <remarks>It writes no depth and ignores the depth test, so it is drawn first and everything else lands on top of it. The colours are linear sRGB-agnostic display values.</remarks>
public sealed class BackgroundPass : FullscreenPass
{
    public static readonly Vector3 Top = BackgroundColors.Top, Bottom = BackgroundColors.Bottom;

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

    // A colour fills it flat; none draws the gradient.
    public void Draw(Vector3? flat = null)
    {
        Bind(Matrix4x4.Identity);
        Program.Set("topColor", flat ?? Top);
        Program.Set("bottomColor", flat ?? Bottom);
        _gl.Disable(EnableCap.DepthTest);
        _gl.DepthMask(false);
        DrawTriangle();
        _gl.DepthMask(true);
    }
}
