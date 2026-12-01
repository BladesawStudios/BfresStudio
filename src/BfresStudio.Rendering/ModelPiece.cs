using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>One shape's part of the uploaded <see cref="ModelMesh"/>: where its triangles lie, the box around them, and what the passes need of its material.</summary>
/// <remarks><see cref="AlphaFunction"/> is the material's alpha test as the shaders number it, 0 for none, and <see cref="Albedo"/> the colour texture the view's own shading draws with. <see cref="Lash"/> and <see cref="Brow"/> are on the card only for a face with <see cref="FaceOpenings"/>. <see cref="Draw"/> draws the triangles with whatever program and mesh are bound.</remarks>
internal readonly record struct ModelPiece(int Model, int Shape, int Material, MaterialData? Data, int FirstIndex, int IndexCount, Vector3 Min, Vector3 Max, ShadingTexture Albedo, int AlphaFunction, float AlphaReference)
{
    public ShadingTexture Lash { get; init; }

    public ShadingTexture Brow { get; init; }

    // The last two of the units every card has, past those a material's own textures take.
    private const int LashUnit = 14, BrowUnit = 15;

    public unsafe void Draw(GL gl) => gl.DrawElements(PrimitiveType.Triangles, (uint)IndexCount, DrawElementsType.UnsignedInt, (void*)(FirstIndex * sizeof(uint)));

    // For a program that reads Openings.glsl; leaves unit 0 active.
    public void BindOpenings(GL gl, ShaderProgram program)
    {
        bool cut = Lash.Texture != 0 && Brow.Texture != 0;
        program.Set("hasOpenings", cut ? 1f : 0f);
        if (!cut) return;
        program.Set("lashMap", LashUnit);
        program.Set("browMap", BrowUnit);
        program.Set("lashTransform", Lash.Transform);
        program.Set("browTransform", Brow.Transform);
        gl.ActiveTexture(TextureUnit.Texture0 + LashUnit);
        gl.BindTexture(TextureTarget.Texture2D, Lash.Texture);
        gl.ActiveTexture(TextureUnit.Texture0 + BrowUnit);
        gl.BindTexture(TextureTarget.Texture2D, Brow.Texture);
        gl.ActiveTexture(TextureUnit.Texture0);
    }
}
