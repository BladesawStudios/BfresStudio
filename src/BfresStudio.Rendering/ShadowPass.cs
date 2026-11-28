using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>What the sun sees of the model: the nearest depth in every direction, which a shader reads to say what lies in another part's shadow.</summary>
/// <remarks><see cref="FromWorld"/> takes a point to the picture's own coordinates, from -1 to 1, and <see cref="Reach"/> is the width of two of its texels in the model's units.</remarks>
internal readonly record struct ShadowMap(uint Texture, Vector3 ToSun, Matrix4x4 FromWorld, float Reach);

/// <summary>A piece that casts a shadow, and the texture that says where it is see-through.</summary>
/// <remarks>An opacity with no texture on the card leaves the piece solid.</remarks>
internal readonly record struct ShadowCaster(ModelPiece Piece, ShadingTexture Opacity);

/// <summary>Draws the <see cref="ShadowMap"/> of the pieces it is given, seen from the sun and fitted to the box around them.</summary>
/// <remarks>The mesh of the pieces must be bound. <see cref="Draw"/> leaves the framebuffer and viewport as it found them, and the first texture unit active. It is used from the GL thread only.</remarks>
internal sealed class ShadowPass(GL gl) : IDisposable
{
    private const uint Side = 4096;
    private ShaderProgram? _program;
    private uint _fbo, _texture;

    public ShadowMap Draw(Vector3 toSun, IReadOnlyList<ShadowCaster> casters)
    {
        _program ??= new ShaderProgram(gl, "shadow", ModelPass.Vertex, ShaderSource.Fragment(ShaderSource.Read("Shadow.frag")));
        Span<int> view = stackalloc int[4];
        gl.GetInteger(GLEnum.Viewport, view);
        gl.GetInteger(GLEnum.DrawFramebufferBinding, out int before);
        if (_fbo == 0) Create();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        gl.Viewport(0, 0, Side, Side);
        gl.ClearDepth(1.0);
        gl.Clear(ClearBufferMask.DepthBufferBit);
        var (fromWorld, radius) = Fit(toSun, casters);
        _program.Use();
        _program.Set("viewProjection", fromWorld);
        _program.Set("opacityMap", 0);
        gl.ActiveTexture(TextureUnit.Texture0);
        // Depths are pushed back by more the steeper a face stands to the sun, so that a grazed face does not shade itself in teeth.
        gl.Enable(EnableCap.PolygonOffsetFill);
        gl.PolygonOffset(4f, 4f);
        foreach (var (piece, opacity) in casters)
        {
            _program.Set("opacityUv", opacity.Uv);
            _program.Set("opacityMask", opacity.Mask);
            _program.Set("opacityBase", opacity.Texture != 0 ? 0f : 1f);
            _program.Set("alphaFunction", piece.AlphaFunction);
            _program.Set("alphaReference", piece.AlphaReference);
            gl.BindTexture(TextureTarget.Texture2D, opacity.Texture);
            piece.Draw(gl);
        }

        gl.Disable(EnableCap.PolygonOffsetFill);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, (uint)before);
        gl.Viewport(view[0], view[1], (uint)view[2], (uint)view[3]);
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
