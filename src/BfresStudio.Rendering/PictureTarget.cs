using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Floating point pictures a pass draws into and a later one reads, with a depth buffer where the pass needs one.</summary>
/// <remarks><see cref="Bind"/> makes it the framebuffer being drawn into and sets the viewport to its size. A picture sampled between its texels blends them. It is used from the GL thread only.</remarks>
internal sealed class PictureTarget : IDisposable
{
    private readonly GL _gl;
    private readonly uint _fbo, _depth;
    private readonly uint[] _textures;

    public PictureTarget(GL gl, string name, int width, int height, bool depth, params InternalFormat[] pictures)
    {
        _gl = gl;
        (Width, Height) = (width, height);
        _fbo = gl.GenFramebuffer();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _textures = [.. pictures.Select(Attach)];
        gl.DrawBuffers([.. pictures.Select((_, i) => DrawBufferMode.ColorAttachment0 + i)]);
        if (depth)
        {
            _depth = gl.GenRenderbuffer();
            gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depth);
            gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.DepthComponent32f, (uint)width, (uint)height);
            gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _depth);
        }

        GLEnum status = gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != GLEnum.FramebufferComplete) throw new GlException("framebuffer", name, status.ToString());
    }

    public int Width { get; }

    public int Height { get; }

    public uint Texture(int index) => _textures[index];

    public void Bind()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, (uint)Width, (uint)Height);
    }

    public void Dispose()
    {
        _gl.DeleteFramebuffer(_fbo);
        if (_depth != 0) _gl.DeleteRenderbuffer(_depth);
        foreach (uint texture in _textures) _gl.DeleteTexture(texture);
    }

    private unsafe uint Attach(InternalFormat format, int index)
    {
        uint texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, texture);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, format, (uint)Width, (uint)Height, 0, PixelFormat.Rgba, PixelType.Float, null);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0 + index, TextureTarget.Texture2D, texture, 0);
        return texture;
    }
}
