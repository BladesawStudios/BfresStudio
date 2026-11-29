using System.Numerics;

namespace BfresStudio;

/// <summary>The small lookups every game's reading of a material is made of.</summary>
/// <remarks>A shader option left at <c>&lt;Default Value&gt;</c> counts as unset, and a texture named <c>dummy</c> as none.</remarks>
internal static class MaterialReading
{
    private const string Unset = "<Default Value>";

    public static string Option(this MaterialData material, string name, string fallback)
    {
        string? value = material.Options.FirstOrDefault(o => o.Key == name).Value;
        return value is null or Unset ? fallback : value;
    }

    // The material's sampler that fills one of the shader's samplers: the one of the same name unless another is assigned.
    public static string SamplerFor(this MaterialData material, string shaderSampler)
    {
        string? assigned = material.SamplerAssigns?.FirstOrDefault(a => a.Key == shaderSampler).Value;
        return assigned is null or "" or Unset ? shaderSampler : assigned;
    }

    public static string? TextureOf(this MaterialData material, string sampler) =>
        material.Textures.FirstOrDefault(t => t.Sampler == sampler && t.Texture.Length > 0 && !t.Texture.Equals("dummy", StringComparison.OrdinalIgnoreCase))?.Texture;

    public static Vector4? Param(this MaterialData material, string name) => material.Params?.Where(p => p.Key == name).Select(p => (Vector4?)p.Value).FirstOrDefault();

    // The turn of a texture matrix in radians, none where the file says nothing of it.
    public static float Turn(this MaterialData material, string name) => material.Turns?.FirstOrDefault(p => p.Key == name).Value ?? 0;

    // The matrix a texture matrix parameter lays a texture through, or null where the material has none of that name.
    public static Matrix3x2? Matrix(this MaterialData material, string name) => material.Param(name) is { } value
        ? TextureMatrix.Of(material.Modes?.FirstOrDefault(p => p.Key == name).Value ?? 0, new Vector2(value.X, value.Y), material.Turn(name), new Vector2(value.Z, value.W))
        : null;
}
