using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Draws a <see cref="ShadedFrame"/> over the whole view, blended by its alpha, so the floor grid shows around the model and the model covers it.</summary>
/// <remarks>A frame already on the card is drawn from its own texture; one in bytes is uploaded when a different frame object arrives. Its rows are top first, so the shader flips them.</remarks>
public sealed unsafe class ShadedImagePass : FullscreenPass
{
    private const string Fragment = """
        #version 430 core
        in vec2 uv;
        uniform sampler2D image;
        out vec4 color;
        void main()
        {
            color = texture(image, vec2(uv.x, 1.0 - uv.y));
        }
        """;

    private readonly GL _gl;
    private uint _texture;
    private ShadedFrame? _uploaded;

    public ShadedImagePass(GL gl) : base(gl, "shaded image", Fragment) => _gl = gl;

    public void Draw(ShadedFrame frame)
    {
        if (frame.Texture == 0 && !ReferenceEquals(frame, _uploaded)) Upload(frame);
        Bind(Matrix4x4.Identity);
        Program.Set("image", 0);
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, frame.Texture != 0 ? frame.Texture : _texture);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        DrawTriangle();
        _gl.Disable(EnableCap.Blend);
        _gl.Enable(EnableCap.DepthTest);
    }

    public override void Dispose()
    {
        if (_texture != 0) _gl.DeleteTexture(_texture);
        _texture = 0;
        base.Dispose();
    }

    private void Upload(ShadedFrame frame)
    {
        if (_texture == 0) _texture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _texture);
        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        fixed (byte* data = frame.Rgba) _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)frame.Width, (uint)frame.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, data);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _uploaded = frame;
    }
}
