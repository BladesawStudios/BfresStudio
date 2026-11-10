using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>The image the viewport draws into: a multisampled colour and depth target and the single-sample texture it resolves to.</summary>
/// <remarks>
/// <see cref="Begin"/> binds the multisampled framebuffer at the given size, recreating it when the size changed, and <see cref="Resolve"/> copies it into <see cref="Texture"/>, which the UI
/// shows. A size of zero in either direction is raised to one so a collapsed panel never makes an incomplete framebuffer.
/// </remarks>
public sealed class ViewportTarget(GL gl) : IDisposable
{
    private const uint Samples = 4;
    private uint _msaaFbo, _msaaColor, _msaaDepth, _resolveFbo;
    private int _width, _height;

    public uint Texture { get; private set; }

    public void Begin(int width, int height)
    {
        width = Math.Max(width, 1);
        height = Math.Max(height, 1);
        if (width != _width || height != _height) Create(width, height);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _msaaFbo);
        gl.Viewport(0, 0, (uint)width, (uint)height);
    }

    public void Resolve()
    {
        gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _msaaFbo);
        gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _resolveFbo);
        gl.BlitFramebuffer(0, 0, _width, _height, 0, 0, _width, _height, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    public void Dispose() => Release();

    private void Create(int width, int height)
    {
        Release();
        (_width, _height) = (width, height);
        _msaaFbo = gl.GenFramebuffer();
        _msaaColor = gl.GenRenderbuffer();
        gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _msaaColor);
        gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, Samples, InternalFormat.Rgba8, (uint)width, (uint)height);
        _msaaDepth = gl.GenRenderbuffer();
        gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _msaaDepth);
        gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, Samples, InternalFormat.DepthComponent32f, (uint)width, (uint)height);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _msaaFbo);
        gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, _msaaColor);
        gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _msaaDepth);
        Check("viewport multisample target");

        Texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, Texture);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, ReadOnlySpan<byte>.Empty);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _resolveFbo = gl.GenFramebuffer();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _resolveFbo);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, Texture, 0);
        Check("viewport resolve target");
    }

    private void Check(string resource)
    {
        GLEnum status = gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != GLEnum.FramebufferComplete) throw new GlException("framebuffer", resource, status.ToString());
    }

    private void Release()
    {
        if (_msaaFbo != 0) gl.DeleteFramebuffer(_msaaFbo);
        if (_resolveFbo != 0) gl.DeleteFramebuffer(_resolveFbo);
        if (_msaaColor != 0) gl.DeleteRenderbuffer(_msaaColor);
        if (_msaaDepth != 0) gl.DeleteRenderbuffer(_msaaDepth);
        if (Texture != 0) gl.DeleteTexture(Texture);
        _msaaFbo = _resolveFbo = _msaaColor = _msaaDepth = Texture = 0;
        _width = _height = 0;
    }
}
