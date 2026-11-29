using System.Numerics;
using Silk.NET.OpenGL;

namespace BfresStudio.Rendering;

/// <summary>One shape's part of the uploaded <see cref="ModelMesh"/>: where its triangles lie, the box around them, and what the passes need of its material.</summary>
/// <remarks><see cref="AlphaFunction"/> is the material's alpha test as the shaders number it, 0 for none, and <see cref="Albedo"/> the colour texture the view's own shading draws with. <see cref="Draw"/> draws the triangles with whatever program and mesh are bound.</remarks>
internal readonly record struct ModelPiece(int Model, int Shape, int Material, MaterialData? Data, int FirstIndex, int IndexCount, Vector3 Min, Vector3 Max, ShadingTexture Albedo, int AlphaFunction, float AlphaReference)
{
    public unsafe void Draw(GL gl) => gl.DrawElements(PrimitiveType.Triangles, (uint)IndexCount, DrawElementsType.UnsignedInt, (void*)(FirstIndex * sizeof(uint)));
}
