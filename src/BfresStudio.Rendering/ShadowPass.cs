using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>What the sun sees of the model: the nearest depth in every direction, which a shader reads to say what lies in another part's shadow.</summary>
/// <remarks><see cref="FromWorld"/> takes a point to the picture's own coordinates, from -1 to 1, and <see cref="Reach"/> is the width of two of its texels in the model's units.</remarks>
internal readonly record struct ShadowMap(uint Texture, Vector3 ToSun, Matrix4x4 FromWorld, float Reach);

/// <summary>A piece that casts a shadow, and the texture that says where it is see-through.</summary>
/// <remarks>An opacity with no texture on the card leaves the piece solid.</remarks>
internal readonly record struct ShadowCaster(ModelPiece Piece, ShadingTexture Opacity)
{
    // With a program in use that takes the opacity and the alpha test; leaves the first texture unit active.
    public static void Draw(GL gl, ShaderProgram program, IReadOnlyList<ShadowCaster> casters)
    {
        program.Set("opacityMap", 0);
        gl.ActiveTexture(TextureUnit.Texture0);
        foreach (var (piece, opacity) in casters)
        {
            program.Set("opacityUv", opacity.Uv);
            program.Set("opacityTransform", opacity.Transform);
            program.Set("opacityMask", opacity.Mask);
            program.Set("opacityBase", opacity.Texture != 0 ? 0f : 1f);
            program.Set("alphaFunction", piece.AlphaFunction);
            program.Set("alphaReference", piece.AlphaReference);
            gl.BindTexture(TextureTarget.Texture2D, opacity.Texture);
            piece.Draw(gl);
        }
    }
}

/// <summary>Draws the <see cref="ShadowMap"/> of the pieces it is given, seen from the sun and fitted to the box around them.</summary>
/// <remarks>The mesh of the pieces must be bound. <see cref="Draw"/> leaves its own framebuffer bound, with the viewport its size, and the first texture unit active. It is used from the GL thread only.</remarks>
internal sealed class ShadowPass(GL gl) : IDisposable
{
    private const uint Side = 4096;
    private ShaderProgram? _program;
    private uint _fbo, _texture;

    public ShadowMap Draw(Vector3 toSun, IReadOnlyList<ShadowCaster> casters)
    {
        _program ??= new ShaderProgram(gl, "shadow", ModelPass.Vertex, ShaderSource.Fragment(ShaderSource.Read("Shadow.frag")));
        if (_fbo == 0) Create();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        gl.Viewport(0, 0, Side, Side);
        gl.ClearDepth(1.0);
        gl.Clear(ClearBufferMask.DepthBufferBit);
        var (fromWorld, radius) = Fit(toSun, casters);
        _program.Use();
        _program.Set("viewProjection", fromWorld);
        ShadowCaster.Draw(gl, _program, casters);
        return new ShadowMap(_texture, toSun, fromWorld, 4 * radius / Side);
    }

    public void Dispose()
    {
        _program?.Dispose();
        _program = null;
        if (_fbo != 0) gl.DeleteFramebuffer(_fbo);
        if (_texture != 0) gl.DeleteTexture(_texture);
        _fbo = _texture = 0;
    }

    // A view along the sun that just holds the ball around the casters, whichever way the sun stands.
    private static (Matrix4x4 FromWorld, float Radius) Fit(Vector3 toSun, IReadOnlyList<ShadowCaster> casters)
    {
        Vector3 min = casters.Count > 0 ? casters.Select(c => c.Piece.Min).Aggregate(Vector3.Min) : Vector3.Zero;
        Vector3 max = casters.Count > 0 ? casters.Select(c => c.Piece.Max).Aggregate(Vector3.Max) : Vector3.Zero;
        Vector3 middle = (min + max) / 2;
        float radius = MathF.Max((max - min).Length() / 2, 0.001f);
        Vector3 up = MathF.Abs(toSun.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        Matrix4x4 view = Matrix4x4.CreateLookAt(middle + toSun * (radius * 2), middle, up);
        return (view * Matrix4x4.CreateOrthographic(radius * 2, radius * 2, radius, radius * 3), radius);
    }

    private unsafe void Create()
    {
        _texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, _texture);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.DepthComponent32f, Side, Side, 0, PixelFormat.DepthComponent, PixelType.Float, null);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureCompareMode, (int)TextureCompareMode.CompareRefToTexture);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureCompareFunc, (int)DepthFunction.Lequal);
        _fbo = gl.GenFramebuffer();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, _texture, 0);
        gl.DrawBuffer(DrawBufferMode.None);
        gl.ReadBuffer(ReadBufferMode.None);
        GLEnum status = gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != GLEnum.FramebufferComplete) throw new GlException("framebuffer", "sun shadow", status.ToString());
    }
}
