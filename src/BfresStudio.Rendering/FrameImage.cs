using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Turns a <see cref="ShadedFrame"/> into a GL texture the interface can show as an image, uploading again only when a different frame object arrives.</summary>
/// <remarks>One texture is kept, so it serves a single picture at a time, such as the material preview; asking for another frame replaces it. Used from the GL thread only.</remarks>
public sealed unsafe class FrameImage(GL gl) : IDisposable
{
    private uint _texture;
    private ShadedFrame? _uploaded;

    public uint Get(ShadedFrame frame)
    {
        if (ReferenceEquals(frame, _uploaded)) return _texture;
        if (_texture == 0) _texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, _texture);
        gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        fixed (byte* data = frame.Rgba) gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)frame.Width, (uint)frame.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, data);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _uploaded = frame;
        return _texture;
    }

    public void Dispose()
    {
        if (_texture != 0) gl.DeleteTexture(_texture);
        _texture = 0;
    }
}
