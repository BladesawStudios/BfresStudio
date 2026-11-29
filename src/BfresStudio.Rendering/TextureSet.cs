using System.Diagnostics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>The decoded textures of one document as GL textures, which can be uploaded a few at a time so that frames are drawn in between.</summary>
/// <remarks>
/// <see cref="Upload"/> takes textures to the card until its time is used, always at least one, and says whether any are left. <see cref="Handle"/> gives a texture, with its channel sources applied,
/// by its name. <see cref="Bring"/> adds pictures from elsewhere, as an animation's are, whose names the document's do not take. It owns the textures it made and is used from the GL thread only.
/// </remarks>
internal sealed unsafe class TextureSet(GL gl, ModelDocument document) : IDisposable
{
    private readonly IReadOnlyList<TextureImage> _images = document.Images ?? [];
    private readonly List<uint> _textures = [];
    private readonly Dictionary<string, uint> _byName = [];
    private readonly Dictionary<string, TextureImage> _brought = [];
    // How many of the document's own images are on the card.
    private int _sent;

    public ModelDocument Document => document;

    // The GL texture of the image with this name, or 0 when the set has none.
    public uint Handle(string name) => _byName.GetValueOrDefault(name);

    // The decoded image behind a name, or null when the document has none.
    public TextureImage? Image(string name) => _images.FirstOrDefault(i => i.Name == name) ?? _brought.GetValueOrDefault(name);

    public void Bring(IEnumerable<TextureImage> images)
    {
        foreach (TextureImage image in images)
        {
            if (_brought.ContainsKey(image.Name) || _images.Any(i => i.Name == image.Name)) continue;
            _brought[image.Name] = image;
            Add(image);
        }
    }

    public bool Upload(TimeSpan budget)
    {
        long started = Stopwatch.GetTimestamp();
        while (_sent < _images.Count)
        {
            Add(_images[_sent++]);
            if (Stopwatch.GetElapsedTime(started) >= budget) break;
        }

        return _sent == _images.Count;
    }

    public void Dispose()
    {
        foreach (uint texture in _textures) gl.DeleteTexture(texture);
        _textures.Clear();
        _byName.Clear();
        _brought.Clear();
        _sent = 0;
    }

    private void Add(TextureImage image)
    {
        uint texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, texture);
        for (int level = 0; level < image.Levels.Count; level++)
        {
            uint width = (uint)Math.Max(1, image.Width >> level), height = (uint)Math.Max(1, image.Height >> level);
            byte[] bytes = image.Levels[level];
            fixed (byte* data = bytes)
            {
                if (image.Encoding is PixelEncoding.Rgba8 or PixelEncoding.Rgba8Srgb) gl.TexImage2D(TextureTarget.Texture2D, level, InternalFormat.Rgba8, width, height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, data);
                else gl.CompressedTexImage2D(TextureTarget.Texture2D, level, Compressed(image.Encoding), width, height, 0, (uint)bytes.Length, data);
            }
        }

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, image.Levels.Count - 1);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)(image.Levels.Count > 1 ? TextureMinFilter.LinearMipmapLinear : TextureMinFilter.Linear));
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleR, Source(image.Channels, 0));
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleG, Source(image.Channels, 1));
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleB, Source(image.Channels, 2));
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureSwizzleA, Source(image.Channels, 3));
        gl.BindTexture(TextureTarget.Texture2D, 0);
        _textures.Add(texture);
        _byName[image.Name] = texture;
    }

    // The stored value is always shown as it is, so the sRGB variants upload as plain unorm: the view has no gamma stage to undo the conversion.
    private static InternalFormat Compressed(PixelEncoding encoding) => encoding switch
    {
        PixelEncoding.Bc1 or PixelEncoding.Bc1Srgb => (InternalFormat)0x83F1,
        PixelEncoding.Bc2 or PixelEncoding.Bc2Srgb => (InternalFormat)0x83F2,
        PixelEncoding.Bc3 or PixelEncoding.Bc3Srgb => (InternalFormat)0x83F3,
        PixelEncoding.Bc4 => (InternalFormat)0x8DBB,
        PixelEncoding.Bc4Snorm => (InternalFormat)0x8DBC,
        PixelEncoding.Bc5 => (InternalFormat)0x8DBD,
        PixelEncoding.Bc5Snorm => (InternalFormat)0x8DBE,
        _ => (InternalFormat)0x8E8C,
    };

    // BNTX numbers a channel's source zero 0, one 1, red 2, green 3, blue 4, alpha 5; GL's swizzle takes the matching enum.
    private static int Source(uint channels, int channel) => (int)((channels >> (8 * channel)) & 0xFF) switch
    {
        0 => 0,
        1 => 1,
        3 => (int)GLEnum.Green,
        4 => (int)GLEnum.Blue,
        5 => (int)GLEnum.Alpha,
        _ => (int)GLEnum.Red,
    };
}
