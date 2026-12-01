using System.Globalization;
using System.Numerics;

namespace BfresStudio.Core.Tests;

internal static class TotkMaterials
{
    // The samplers and textures are given as "name=value" pairs.
    public static MaterialData Material(string textures, string assigns = "", string options = "")
    {
        static List<KeyValuePair<string, string>> Pairs(string text) =>
            [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=', 2)).Select(p => new KeyValuePair<string, string>(p[0], p[1]))];

        return new MaterialData("Mt", "material", "material", Pairs(options), [.. Pairs(textures).Select(p => new MaterialTexture(p.Key, p.Value))], 0, 0, SamplerAssigns: Pairs(assigns));
    }

    public static Vector3 Rgb(string text) =>
        text.Split(' ').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray() is [var r, var g, var b] ? new Vector3(r, g, b) : default;

    public static MaterialData With(MaterialData material, params (string Name, string Value)[] colours) =>
        material with { Params = [.. colours.Select(c => new KeyValuePair<string, Vector4>(c.Name, new Vector4(Rgb(c.Value), 1)))] };
}
