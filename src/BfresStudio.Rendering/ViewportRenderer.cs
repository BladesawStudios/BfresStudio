using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws the viewport's scene into an image of the requested size and returns the texture the UI shows.</summary>
/// <remarks>
/// A frame is the background gradient, then the floor grid. It owns its target and passes and is used from the GL thread only. After <see cref="Render"/> the default
/// framebuffer is bound again, so the UI's own drawing continues unaffected.
/// </remarks>
public sealed class ViewportRenderer : IDisposable
{
    private readonly GL _gl;
    private readonly ViewportTarget _target;
    private readonly BackgroundPass _background;
    private readonly GridPass _grid;

    public ViewportRenderer(GL gl)
    {
        _gl = gl;
        _target = new ViewportTarget(gl);
        _background = new BackgroundPass(gl);
        _grid = new GridPass(gl);
    }

    public uint Render(OrbitCamera camera, ViewportSettings settings, int width, int height)
    {
        _target.Begin(width, height);
        _gl.ClearDepth(1.0);
        _gl.Clear(ClearBufferMask.DepthBufferBit | ClearBufferMask.ColorBufferBit);
        Matrix4x4 viewProjection = camera.View * camera.Projection(Math.Max(width, 1) / (float)Math.Max(height, 1));
        _background.Draw();
        _grid.Draw(camera, viewProjection, settings);
        _target.Resolve();
        return _target.Texture;
    }

    public void Dispose()
    {
        _grid.Dispose();
        _background.Dispose();
        _target.Dispose();
    }
}
