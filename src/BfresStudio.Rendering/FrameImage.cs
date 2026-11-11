using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>Turns <see cref="ShadedFrame"/>s into GL textures the interface can show as images, uploading each frame object once.</summary>
/// <remarks>
/// A texture is kept for every frame asked for, since a draw list names its textures and runs after all of them were requested (a grid of thumbnails needs one each). When more than
/// <see cref="Capacity"/> are held the least recently used go, which is what drops the pictures of frames that were replaced. Used from the GL thread only.
/// </remarks>
public sealed unsafe class FrameImage(GL gl) : IDisposable
{
    private const int Capacity = 128;
    private readonly Dictionary<ShadedFrame, (uint Texture, long Used)> _textures = new(ReferenceEqualityComparer.Instance);
    private long _tick;

    public uint Get(ShadedFrame frame)
    {
        if (_textures.TryGetValue(frame, out var known))
        {
            _textures[frame] = (known.Texture, ++_tick);
            return known.Texture;
        }

        if (_textures.Count >= Capacity)
        {
            ShadedFrame oldest = _textures.MinBy(p => p.Value.Used).Key;
            gl.DeleteTexture(_textures[oldest].Texture);
            _textures.Remove(oldest);
        }

        uint texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, texture);
        gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        fixed (byte* data = frame.Rgba) gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)frame.Width, (uint)frame.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, data);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        _textures[frame] = (texture, ++_tick);
        return texture;
    }

    public void Dispose()
    {
        foreach (var (texture, _) in _textures.Values) gl.DeleteTexture(texture);
        _textures.Clear();
    }
}
