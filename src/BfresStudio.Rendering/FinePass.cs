using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Takes what is drawn into a picture twice as fine as the view and lays it down on the view, so edges and the finest detail come out as in the game, which draws the same way.</summary>
/// <remarks>
/// <see cref="Begin"/> takes the view's size from the viewport and binds an empty fine picture with the viewport set to it. <see cref="Lay"/> binds the framebuffer and viewport that were there before and
/// puts the picture over what they hold: each pixel the mean of its four as light, each of its samples the depth of one of them. It leaves the depth test on, blending off and the first texture unit
/// active. It is used from the GL thread only.
/// </remarks>
internal sealed class FinePass(GL gl) : FullscreenPass(gl, "fine picture", ShaderSource.Fragment(ShaderSource.Read("Fine.frag")))
{
    private const int Finer = 2;
    private readonly GL _gl = gl;
    private PictureTarget? _picture;
    private uint _view;
    private int _width, _height;

    public void Begin()
    {
        Span<int> viewport = stackalloc int[4];
        _gl.GetInteger(GLEnum.Viewport, viewport);
        _gl.GetInteger(GLEnum.DrawFramebufferBinding, out int view);
        (_view, _width, _height) = ((uint)view, viewport[2], viewport[3]);
        if (_picture is null || _picture.Width != _width * Finer || _picture.Height != _height * Finer)
        {
            _picture?.Dispose();
            _picture = new PictureTarget(_gl, "fine picture", _width * Finer, _height * Finer, depth: true, InternalFormat.Rgba8);
        }

        _picture.Bind();
        Span<float> nothing = stackalloc float[4];
        _gl.ClearBuffer(BufferKind.Color, 0, nothing);
        _gl.ClearDepth(1.0);
        _gl.Clear(ClearBufferMask.DepthBufferBit);
    }

    public void Lay()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _view);
        _gl.Viewport(0, 0, (uint)_width, (uint)_height);
        Program.Use();
        Program.Set("fineColour", 0);
        Program.Set("fineDepth", 1);
        _gl.ActiveTexture(TextureUnit.Texture1);
        _gl.BindTexture(TextureTarget.Texture2D, _picture!.Depth);
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, _picture.Texture(0));
        // The picture's colours are already weighted by their cover, and the view keeps its own alpha.
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFuncSeparate(BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.Zero, BlendingFactor.One);
        DrawTriangle();
        _gl.Disable(EnableCap.Blend);
    }

    public override void Dispose()
    {
        _picture?.Dispose();
        _picture = null;
        base.Dispose();
    }
}
