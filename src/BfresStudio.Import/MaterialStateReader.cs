using System.Numerics;
using BfresSharp.Model.Material;

namespace BfresStudio.Import;

/// <summary>Reads what a material says besides its textures and options: its shader parameters, and from its render info the alpha test and the blending.</summary>
/// <remarks>Of the parameters the one- and four-component floats and the texture matrices are read, and of those matrices their turns and modes apart. Only Switch files are read, so the values are little endian.</remarks>
internal static class MaterialStateReader
{
    // A texture matrix is stored as its mode, scale X and Y, a rotation, and shift X and Y; the rotation is read by TurnsOf and the mode by ModesOf.
    public static List<KeyValuePair<string, Vector4>> ParamsOf(Material material, IReadOnlyDictionary<ulong, string>? names) =>
        [.. material.ShaderParams.Values.Where(p => p.Type is ShaderParamType.Float or ShaderParamType.Float4 or ShaderParamType.TexSrt or ShaderParamType.TexSrtEx)
            .Select(p => new KeyValuePair<string, Vector4>(BfresImporter.Named(p.Name, names), Packed(p.Type, ShaderParamValues.ReadFloats(material, p, bigEndian: false))))];

    public static List<KeyValuePair<string, float>> TurnsOf(Material material, IReadOnlyDictionary<ulong, string>? names) =>
        [.. Matrices(material).Select(p => new KeyValuePair<string, float>(BfresImporter.Named(p.Name, names), ShaderParamValues.ReadFloats(material, p, bigEndian: false) is [_, _, _, var turn, ..] ? turn : 0))];

    public static List<KeyValuePair<string, int>> ModesOf(Material material, IReadOnlyDictionary<ulong, string>? names) =>
        [.. Matrices(material).Select(p => new KeyValuePair<string, int>(BfresImporter.Named(p.Name, names), ShaderParamValues.ReadInts(material, p, bigEndian: false) is [var mode, ..] ? mode : 0))];

    private static IEnumerable<ShaderParam> Matrices(Material material) => material.ShaderParams.Values.Where(p => p.Type is ShaderParamType.TexSrt or ShaderParamType.TexSrtEx);

    // The material's alpha test from its render info (gsys_alpha_test_enable, _func and _value), or null when it has none turned on.
    public static AlphaClip? AlphaClipOf(Material material, IReadOnlyDictionary<ulong, string>? names)
    {
        string? enable = null, function = null;
        float reference = 0.5f;
        foreach (var (name, info) in Infos(material, names))
        {
            switch (name)
            {
                case "gsys_alpha_test_enable": enable = info.Strings.FirstOrDefault(); break;
                case "gsys_alpha_test_func": function = info.Strings.FirstOrDefault(); break;
                case "gsys_alpha_test_value" when info.Floats.Length > 0: reference = info.Floats[0]; break;
            }
        }

        return enable == "true" ? new AlphaClip(function ?? "gequal", reference) : null;
    }

    // Only a translucent or custom material that blends colour is put over what is behind it; a destination factor of one makes it add its light.
    public static MaterialBlend BlendOf(Material material, IReadOnlyDictionary<ulong, string>? names)
    {
        Dictionary<string, string?> said = [];
        foreach (var (name, info) in Infos(material, names)) said[name] = info.Strings.FirstOrDefault();
        if (said.GetValueOrDefault("gsys_render_state_mode") is not ("translucent" or "custom") || said.GetValueOrDefault("gsys_render_state_blend_mode") != "color") return MaterialBlend.Opaque;
        return said.GetValueOrDefault("gsys_color_blend_rgb_dst_func") switch
        {
            "one" => MaterialBlend.Additive,
            "one_minus_src_alpha" => MaterialBlend.Alpha,
            _ => MaterialBlend.Opaque,
        };
    }

    private static IEnumerable<(string Name, RenderInfo Info)> Infos(Material material, IReadOnlyDictionary<ulong, string>? names) =>
        Enumerable.Range(0, material.RenderInfos.Count).Select(i => material.RenderInfos.Values[i]).Select(info => (BfresImporter.Named(info.Name, names), info));

    private static Vector4 Packed(ShaderParamType type, float[] values) => (type, values) switch
    {
        (ShaderParamType.TexSrt or ShaderParamType.TexSrtEx, [_, var scaleX, var scaleY, _, var shiftX, var shiftY, ..]) => new Vector4(scaleX, scaleY, shiftX, shiftY),
        (_, [var x, var y, var z, var w]) => new Vector4(x, y, z, w),
        (_, [var x, ..]) => new Vector4(x, 0, 0, 0),
        _ => default,
    };
}
