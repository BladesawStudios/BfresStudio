using System.Buffers.Binary;
using BfresSharp.Model;
using BfresSharp.Model.Material;

namespace BfresStudio.Import;

/// <summary>Reads a material's shader parameters, render info and shader options whole, and prepares changes to them.</summary>
/// <remarks>
/// A change is returned as a step that makes it (true) or takes it back (false); nothing is changed until the step runs. Only the numbers that differ are written, so every other byte of a
/// parameter stays as it was. Only Switch files are read, so the values are little endian.
/// </remarks>
internal static class MaterialSettings
{
    public static List<MaterialSetting> Parameters(Material material, IReadOnlyDictionary<ulong, string>? names) =>
        [.. material.ShaderParams.Values.Where(p => Held(material, p)).Select(p => Parameter(material, p, BfresImporter.Named(p.Name, names)))];

    public static List<MaterialSetting> RenderInfos(Material material, IReadOnlyDictionary<ulong, string>? names) =>
        [.. material.RenderInfos.Values.Select(i => Info(i, BfresImporter.Named(i.Name, names)))];

    public static Action<bool> ChangeParameter(Material material, MaterialSetting wanted, IReadOnlyDictionary<ulong, string>? names)
    {
        ShaderParam param = material.ShaderParams.Values.FirstOrDefault(p => Held(material, p) && BfresImporter.Named(p.Name, names) == wanted.Name)
            ?? throw new InvalidOperationException($"The material has no parameter {wanted.Name}.");
        MaterialSetting now = Parameter(material, param, wanted.Name);
        Check(now, wanted);
        byte[] before = material.ShaderParamData.AsSpan(param.DataOffset, param.DataSize).ToArray(), after = [.. before];
        for (int i = 0; i < now.Count; i++)
            if (!now.Numbers[i].Equals(wanted.Numbers[i])) BinaryPrimitives.WriteInt32LittleEndian(after.AsSpan(i * 4), Word(wanted.Kind, i, wanted.Numbers[i]));
        return forward => (forward ? after : before).CopyTo(material.ShaderParamData, param.DataOffset);
    }

    public static Action<bool> ChangeRenderInfo(Material material, MaterialSetting wanted, IReadOnlyDictionary<ulong, string>? names)
    {
        RenderInfo info = InfoNamed(material, wanted.Name, names);
        MaterialSetting now = Info(info, wanted.Name);
        Check(now, wanted);
        if (wanted.Words.Any(string.IsNullOrWhiteSpace)) throw new InvalidOperationException($"{wanted.Name} cannot be empty.");
        return forward => Set(info, forward ? wanted : now);
    }

    // A render info that holds one word, given another.
    public static Action<bool> ChangeWord(Material material, string name, string word, IReadOnlyDictionary<ulong, string>? names)
    {
        MaterialSetting now = Info(InfoNamed(material, name, names), name);
        if (now.Kind != MaterialSettingKind.Text || now.Count != 1) throw new InvalidOperationException($"{name} does not hold a word.");
        return ChangeRenderInfo(material, now with { Words = [word] }, names);
    }

    public static Action<bool> ChangeOption(Material material, string name, string value, IReadOnlyDictionary<ulong, string>? names)
    {
        ResDict<string> options = material.ShaderAssign.ShaderOptions;
        string key = options.Keys.FirstOrDefault(k => BfresImporter.Named(k, names) == name) ?? throw new InvalidOperationException($"The material has no shader option {name}.");
        string before = options[key];
        return forward => options[key] = forward ? value : before;
    }

    // A parameter whose value lies outside the material's block is left alone.
    private static bool Held(Material material, ShaderParam param) => param.DataOffset + param.DataSize <= material.ShaderParamData.Length;

    private static MaterialSetting Parameter(Material material, ShaderParam param, string name)
    {
        MaterialSettingKind kind = param.Type switch
        {
            <= ShaderParamType.Bool4 => MaterialSettingKind.Bool,
            <= ShaderParamType.Int4 => MaterialSettingKind.Int,
            <= ShaderParamType.UInt4 => MaterialSettingKind.UInt,
            ShaderParamType.TexSrt or ShaderParamType.TexSrtEx => MaterialSettingKind.TextureMatrix,
            _ => MaterialSettingKind.Float,
        };
        int[] words = ShaderParamValues.ReadInts(material, param, bigEndian: false);
        return new MaterialSetting(name, kind, [.. words.Select((word, i) => Number(kind, i, word))], []);
    }

    // A texture matrix starts with its mode, a whole number, and a seventh word it may end with is one too.
    private static bool IsWhole(MaterialSettingKind kind, int component) => kind != MaterialSettingKind.Float && (kind != MaterialSettingKind.TextureMatrix || component is 0 or >= 6);

    // Each branch is made a double by itself: left to find a common type, they would meet in a float and round large whole numbers.
    private static double Number(MaterialSettingKind kind, int component, int word)
    {
        if (!IsWhole(kind, component)) return BitConverter.Int32BitsToSingle(word);
        return kind == MaterialSettingKind.UInt ? (double)(uint)word : word;
    }

    private static int Word(MaterialSettingKind kind, int component, double number)
    {
        if (!IsWhole(kind, component)) return BitConverter.SingleToInt32Bits((float)number);
        (double least, double most) = kind == MaterialSettingKind.UInt ? (0d, uint.MaxValue) : ((double)int.MinValue, int.MaxValue);
        if (number != Math.Floor(number) || number < least || number > most) throw new InvalidOperationException($"{number} is not a whole number the setting can hold.");
        return kind == MaterialSettingKind.UInt ? unchecked((int)(uint)number) : (int)number;
    }

    private static RenderInfo InfoNamed(Material material, string name, IReadOnlyDictionary<ulong, string>? names) =>
        material.RenderInfos.Values.FirstOrDefault(i => BfresImporter.Named(i.Name, names) == name) ?? throw new InvalidOperationException($"The material has no render info {name}.");

    private static MaterialSetting Info(RenderInfo info, string name) => info.Type switch
    {
        RenderInfoType.Int32 => new MaterialSetting(name, MaterialSettingKind.Int, [.. info.Ints.Select(i => (double)i)], []),
        RenderInfoType.Single => new MaterialSetting(name, MaterialSettingKind.Float, [.. info.Floats.Select(f => (double)f)], []),
        _ => new MaterialSetting(name, MaterialSettingKind.Text, [], [.. info.Strings]),
    };

    private static void Set(RenderInfo info, MaterialSetting setting)
    {
        if (setting.Kind == MaterialSettingKind.Int) info.SetValue([.. setting.Numbers.Select((n, i) => Word(MaterialSettingKind.Int, i, n))]);
        else if (setting.Kind == MaterialSettingKind.Float) info.SetValue([.. setting.Numbers.Select(n => (float)n)]);
        else info.SetValue([.. setting.Words]);
    }

    private static void Check(MaterialSetting now, MaterialSetting wanted)
    {
        if (now.Kind != wanted.Kind || now.Count != wanted.Count) throw new InvalidOperationException($"{now.Name} holds {now.Count} value(s) of another sort.");
        if (now.Holds(wanted)) throw new InvalidOperationException($"{now.Name} already has that value.");
    }
}
