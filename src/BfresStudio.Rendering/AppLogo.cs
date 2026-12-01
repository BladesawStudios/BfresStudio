using Silk.NET.OpenGL;
using StbImageSharp;

namespace BfresStudio.Rendering;

/// <summary>The application's icon as a GL texture, for the title bar.</summary>
/// <remarks>It has mip levels, so it can be drawn at whatever size the display needs. Used from the GL thread only.</remarks>
public sealed class AppLogo : IDisposable
{
    private readonly GL _gl;

    public AppLogo(GL gl)
    {
        _gl = gl;
        using Stream? stream = typeof(AppLogo).Assembly.GetManifestResourceStream("logo.png");
        if (stream is null) return;
        ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        byte[] data = image.Data;
        Handle = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, Handle);
        unsafe
        {
            fixed (byte* p = data) gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)image.Width, (uint)image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p);
        }

        gl.GenerateMipmap(TextureTarget.Texture2D);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.BindTexture(TextureTarget.Texture2D, 0);
    }

    // 0 when the icon can't be read.
    public uint Handle { get; }

    public void Dispose()
    {
        if (Handle != 0) _gl.DeleteTexture(Handle);
    }
}
