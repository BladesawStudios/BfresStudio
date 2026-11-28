using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>What a shader with a sun reads of the whole view: where the surface seen in each pixel is, and how much of the sun reaches it.</summary>
/// <remarks>
/// <see cref="Positions"/> is as large as the picture being drawn and holds each pixel's point in the model's units with 1 beside it, and zero where nothing is seen. <see cref="Light"/> is half that large:
/// in red 1 where nothing stands between the surface and the sun and 0 deep in a shadow, in green less than 1 where the surface steps back steeply, both smoothed along surfaces.
/// </remarks>
internal readonly record struct SunView(Vector3 ToSun, uint Positions, uint Light);

/// <summary>Draws the <see cref="SunView"/> of the pieces it is given: their shadows as the sun sees them, the surfaces as the camera does, and from both the sun that reaches each pixel.</summary>
/// <remarks>
/// The mesh of the pieces must be bound, and binding it again afterwards is the caller's part. <see cref="Draw"/> takes the view's size from the viewport, leaves the framebuffer and viewport as it found
/// them, the depth test on and the first texture unit active. It is used from the GL thread only.
/// </remarks>
internal sealed class SunPasses(GL gl) : IDisposable
{
    private readonly ShadowPass _shadows = new(gl);
    private readonly SeenPass _seen = new(gl);
    private SunLightPass? _light;

    public SunView Draw(Vector3 toSun, IReadOnlyList<ShadowCaster> casters, in Matrix4x4 viewProjection, Vector3 eye)
    {
        Span<int> view = stackalloc int[4];
        gl.GetInteger(GLEnum.Viewport, view);
        gl.GetInteger(GLEnum.DrawFramebufferBinding, out int before);
        ShadowMap shadow = _shadows.Draw(toSun, casters);
        SeenSurfaces seen = _seen.Draw(casters, viewProjection, eye, view[2], view[3]);
        _light ??= new SunLightPass(gl);
        uint light = _light.Draw(shadow, seen, viewProjection, eye);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, (uint)before);
        gl.Viewport(view[0], view[1], (uint)view[2], (uint)view[3]);
        return new SunView(toSun, seen.Positions, light);
    }

    public void Dispose()
    {
        _light?.Dispose();
        _light = null;
        _seen.Dispose();
        _shadows.Dispose();
    }
}
