using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Works out, half as fine as the surfaces seen, how much of the sun reaches each from the <see cref="ShadowMap"/> and where they step back steeply, and smooths both so their edges are clean once cut hard.</summary>
/// <remarks><see cref="Draw"/> leaves its own framebuffer bound, the depth test on and the first texture unit active. It is used from the GL thread only.</remarks>
internal sealed class SunLightPass(GL gl) : FullscreenPass(gl, "sun light", ShaderSource.Fragment(ShaderSource.Read("SunLight.frag")))
{
    private readonly GL _gl = gl;
    private PictureTarget? _first, _second;

    public uint Draw(in ShadowMap shadow, in SeenSurfaces seen, in Matrix4x4 viewProjection, Vector3 eye)
    {
        Resize(Math.Max(seen.Width / 2, 1), Math.Max(seen.Height / 2, 1));
        Bind(viewProjection);
        Program.Set("eye", eye);
        Program.Set("positions", 0);
        Program.Set("normals", 1);
        Program.Set("shadowMap", 2);
        Program.Set("previous", 3);
        Program.Set("shadowFromWorld", shadow.FromWorld);
        Program.Set("shadowReach", shadow.Reach);
        Program.Set("toSun", shadow.ToSun);
        Bind(0, seen.Positions);
        Bind(1, seen.Normals);
        Bind(2, shadow.Texture);
        _gl.Disable(EnableCap.DepthTest);
        // The first drawing works both pictures out; the four after it smooth across and down, twice over.
        Into(_first!, 0, 0, 0);
        for (int i = 0; i < 2; i++)
        {
            Into(_second!, _first!.Texture(0), 1, 0);
            Into(_first, _second!.Texture(0), 0, 1);
        }

        _gl.Enable(EnableCap.DepthTest);
        _gl.ActiveTexture(TextureUnit.Texture0);
        return _first!.Texture(0);
    }

    public override void Dispose()
    {
        _first?.Dispose();
        _second?.Dispose();
        _first = _second = null;
        base.Dispose();
    }

    private void Into(PictureTarget target, uint previous, int across, int down)
    {
        // Unbound before it is drawn into, so no picture is ever read while it is written.
        Bind(3, previous);
        target.Bind();
        Program.Set("acrossStep", across);
        Program.Set("downStep", down);
        DrawTriangle();
    }

    private void Bind(int unit, uint texture)
    {
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        _gl.BindTexture(TextureTarget.Texture2D, texture);
    }

    private void Resize(int width, int height)
    {
        if (_first is not null && _first.Width == width && _first.Height == height) return;
        _first?.Dispose();
        _second?.Dispose();
        _first = new PictureTarget(_gl, "sun light", width, height, depth: false, InternalFormat.RG16f);
        _second = new PictureTarget(_gl, "sun light smoothing", width, height, depth: false, InternalFormat.RG16f);
    }
}
