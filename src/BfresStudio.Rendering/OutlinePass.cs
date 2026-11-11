using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>The orange outline Blender draws around the selected object, in screen space.</summary>
/// <remarks>
/// <see cref="BeginMask"/> binds a one-channel target the size of the viewport; the caller draws the selected shape into it in white. <see cref="Draw"/> then shades every pixel outside the shape that
/// has a shape pixel within a couple of pixels, so the line has a constant width on screen whatever the distance. Both run before and after the scene's own target is bound, so neither touches it.
/// </remarks>
public sealed class OutlinePass : IDisposable
{
    private const string Vertex = """
        #version 430 core
        out vec2 uv;
        void main()
        {
            vec2 p = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2);
            uv = p;
            gl_Position = vec4(p * 2.0 - 1.0, 0.0, 1.0);
        }
        """;

    private const string Fragment = """
        #version 430 core
        in vec2 uv;
        uniform sampler2D mask;
        uniform vec4 texelSize;
        uniform vec3 tint;
        out vec4 color;
        void main()
        {
            if (texture(mask, uv).r > 0.5) discard;
            float hit = 0.0;
            for (int i = 0; i < 12; i++)
            {
                float a = 6.2831853 * float(i) / 12.0;
                vec2 d = vec2(cos(a), sin(a)) * texelSize.xy;
                hit = max(hit, texture(mask, uv + d * 1.5).r);
                hit = max(hit, texture(mask, uv + d * 2.5).r * 0.8);
            }

            if (hit < 0.05) discard;
            color = vec4(tint, min(hit * 1.2, 1.0));
        }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _program;
    private readonly uint _vao;
    private uint _fbo, _texture;
    private int _width, _height;

    public OutlinePass(GL gl)
    {
        _gl = gl;
        _program = new ShaderProgram(gl, "outline", Vertex, Fragment);
        _vao = gl.GenVertexArray();
    }

    /// <summary>Binds the mask target at this size and clears it; draw the selected shape in white, then bind the scene's target again.</summary>
    public void BeginMask(int width, int height)
    {
        if (width != _width || height != _height) Create(width, height);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, (uint)width, (uint)height);
        _gl.ClearColor(0f, 0f, 0f, 0f);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    }

    public void Draw(Vector3 color)
    {
        _program.Use();
        _program.Set("mask", 0);
        _program.Set("texelSize", new Vector4(1f / _width, 1f / _height, 0, 0));
        _program.Set("tint", color);
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, _texture);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        _gl.BindVertexArray(0);
        _gl.Disable(EnableCap.Blend);
        _gl.Enable(EnableCap.DepthTest);
    }

    public void Dispose()
    {
        Release();
        _program.Dispose();
        _gl.DeleteVertexArray(_vao);
    }

    private unsafe void Create(int width, int height)
    {
        Release();
        (_width, _height) = (width, height);
        _texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _texture);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.R8, (uint)width, (uint)height, 0, PixelFormat.Red, PixelType.UnsignedByte, null);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _fbo = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _texture, 0);
        GLEnum status = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != GLEnum.FramebufferComplete) throw new GlException("framebuffer", "outline mask", status.ToString());
    }

    private void Release()
    {
        if (_fbo != 0) _gl.DeleteFramebuffer(_fbo);
        if (_texture != 0) _gl.DeleteTexture(_texture);
        _fbo = _texture = 0;
        _width = _height = 0;
    }
}
