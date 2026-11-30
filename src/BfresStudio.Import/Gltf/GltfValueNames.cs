using System.Globalization;
using System.Text;

namespace BfresStudio.Import;

/// <summary>One number glTF cannot animate by itself, which travels as a shape key: a shader parameter's, a sampler's choice of a texture, or whether a material or a bone is drawn.</summary>
/// <remarks>
/// Each is written as a name: <c>Material|param.X</c> (with <c>#</c> after it for a whole number), <c>Material|sampler=Texture</c> (1 while the sampler shows that texture), <c>Material|visible</c> and
/// <c>bone|Bone|visible</c>.
/// </remarks>
internal abstract record GltfValue
{
    public abstract string Name { get; }

    // The material a value belongs to, or null for one that is a bone's.
    public static string? MaterialOf(GltfValue value) => value switch
    {
        GltfParamValue p => p.Material,
        GltfPatternValue p => p.Material,
        GltfMaterialShown p => p.Material,
        _ => null,
    };
}

/// <summary>A number of a material's shader parameter.</summary>
/// <remarks><see cref="Offset"/> is the byte of the parameter's value it gives.</remarks>
internal sealed record GltfParamValue(string Material, string Param, bool Matrix, int Offset, bool Integer) : GltfValue
{
    public override string Name => $"{Material}|{Param}.{MaterialValues.Field(Matrix, Offset)}{(Integer ? "#" : "")}";
}

/// <summary>Whether one of a material's samplers shows a texture.</summary>
/// <remarks>The values of a sampler's textures are 1 for the one it shows and 0 for the rest.</remarks>
internal sealed record GltfPatternValue(string Material, string Sampler, string Texture) : GltfValue
{
    public override string Name => $"{Material}|{Sampler}={Texture}";
}

/// <summary>Whether a material is drawn.</summary>
/// <remarks>1 is drawn and 0 is not.</remarks>
internal sealed record GltfMaterialShown(string Material) : GltfValue
{
    public override string Name => $"{Material}|visible";
}

/// <summary>Whether the shapes hung from a bone are drawn.</summary>
/// <remarks>1 is drawn and 0 is not.</remarks>
internal sealed record GltfBoneShown(string Bone) : GltfValue
{
    public override string Name => $"bone|{Bone}|visible";
}

/// <summary>Writes the names of shape keys and reads them back.</summary>
/// <remarks>
/// A name is its value's, followed where the slider does not stand for 0 to 1 by what it does, as <c>[-2..5]</c>. A shape key's name holds 63 bytes. Where a value's name is too long for that it is cut and
/// ends in a number made from the whole of it, so that it can be told which value it was from the values there could be.
/// </remarks>
internal static class GltfValueNames
{
    private const int Longest = 63;
    // A cut name's last characters: the mark and eight digits.
    private const int Mark = 9;

    public static string Encode(GltfValue value, GltfRange range)
    {
        string name = value.Name, suffix = range == GltfRange.Plain ? "" : string.Create(CultureInfo.InvariantCulture, $" [{range.Low}..{range.High}]");
        int room = Longest - suffix.Length;
        if (Encoding.UTF8.GetByteCount(name) <= room) return name + suffix;
        int length = Math.Min(name.Length, room - Mark);
        while (Encoding.UTF8.GetByteCount(name.AsSpan(0, length)) > room - Mark) length--;
        return name[..length] + Hash(name) + suffix;
    }

    // The values there could be, by what their names are looked up by.
    public static Dictionary<string, GltfValue> Index(IEnumerable<GltfValue> values)
    {
        Dictionary<string, GltfValue> known = new(StringComparer.Ordinal);
        foreach (GltfValue value in values) known[value.Name] = known[Hash(value.Name)] = value;
        return known;
    }

    // The value a name stands for and what its slider does, or null. known is an Index of the values there could be.
    public static (GltfValue Value, GltfRange Range)? Decode(string name, IReadOnlyDictionary<string, GltfValue> known)
    {
        GltfRange range = GltfRange.Plain;
        int open = name.LastIndexOf(" [", StringComparison.Ordinal);
        if (open > 0 && name.EndsWith(']') && name[(open + 2)..^1].Split("..") is [var low, var high] && Number(low) is { } from && Number(high) is { } to && to > from)
            (name, range) = (name[..open], new GltfRange(from, to));
        if (IsCut(name)) return known.TryGetValue(name[^Mark..], out GltfValue? cut) ? (cut, range) : null;
        return (known.GetValueOrDefault(name) ?? Parse(name)) is { } value ? (value, range) : null;
    }

    private static float? Number(string text) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number) ? number : null;

    private static GltfValue? Parse(string name)
    {
        string[] parts = name.Split('|');
        if (parts is ["bone", var bone, "visible"]) return new GltfBoneShown(bone);
        if (parts is not [var material, var rest] || material.Length == 0) return null;
        if (rest == "visible") return new GltfMaterialShown(material);
        int equals = rest.IndexOf('=');
        if (equals > 0) return new GltfPatternValue(material, rest[..equals], rest[(equals + 1)..]);
        bool integer = rest.EndsWith('#');
        if (integer) rest = rest[..^1];
        int dot = rest.LastIndexOf('.');
        return dot > 0 && MaterialValues.At(rest[(dot + 1)..]) is var (offset, matrix) ? new GltfParamValue(material, rest[..dot], matrix, offset, integer) : null;
    }

    // FNV-1a, which gives the same number on every run.
    private static string Hash(string name)
    {
        uint hash = 2166136261u;
        foreach (byte b in Encoding.UTF8.GetBytes(name)) hash = (hash ^ b) * 16777619u;
        return $"~{hash:x8}";
    }

    private static bool IsCut(string name) => name.Length > Mark && name[^Mark] == '~' && name.AsSpan(name.Length - Mark + 1).ToArray().All(char.IsAsciiHexDigit);
}
