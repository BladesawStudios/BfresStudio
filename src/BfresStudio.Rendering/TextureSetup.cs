using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>How the textures the passes draw from are sampled.</summary>
/// <remarks>Used from the GL thread only.</remarks>
internal static class TextureSetup
{
    // For the bound 2D texture: one filter both ways, with the edges clamped.
    public static void Clamped(GL gl, TextureMagFilter filter = TextureMagFilter.Linear)
    {
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)filter);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)filter);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
    }
}
