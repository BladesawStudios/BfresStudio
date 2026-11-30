using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>Makes one material's part of a file's material animation of a material track.</summary>
/// <remarks>
/// Its curves and constants come in the order the file's index words expect: the parameters', then the texture patterns', then visibility. A parameter's float curves come before its whole-number ones.
/// </remarks>
internal static class MaterialItemWriter
{
    private const ushort None = ushort.MaxValue;

    // textures gives the file's number for each of the clip's; before counts the curves of the materials ahead of this one.
    public static MaterialAnimItem Write(MaterialTrack track, MaterialAnimItem? old, int[] textures, bool switch2, IReadOnlyDictionary<ulong, string>? names, int before)
    {
        MaterialAnimItem item = new() { Name = old?.Name ?? track.Material, NameHash = old?.NameHash ?? 0, InfoIndex = old?.InfoIndex ?? 0 };
        Params(item, track, old, switch2, names);
        int parameters = item.Curves.Count;
        Patterns(item, track, old, textures, switch2, names);
        int patterns = item.Curves.Count - parameters;
        // Where the file's visibility sits among this material's own curves, or its constants.
        ushort curve = None, constant = None;
        if (track.Visibility is { } visible && IsConstant(visible))
        {
            constant = (ushort)item.Constants.Count;
            item.Constants.Add(new AnimConstant(0, visible.Keys[0].Value >= 0.5f ? 1u : 0u));
        }
        else if (track.Visibility is { } changing)
        {
            curve = (ushort)item.Curves.Count;
            item.Curves.Add(CurveWriter.Bool(changing, 0, switch2));
        }

        item.ShaderParamCurveIndex = item.ParamAnimInfos.Count > 0 ? (ushort)before : None;
        item.TexturePatternCurveIndex = item.PatternAnimInfos.Count > 0 ? (ushort)(before + parameters) : None;
        item.VisualConstantIndex = track.Visibility is not null ? (ushort)(before + parameters + patterns) : None;
        item.VisualCurveIndex = curve;
        item.BeginVisualConstantIndex = constant;
        return item;
    }

    // A stored material as it is, its places among the animation's curves moved on by the number given.
    public static MaterialAnimItem Moved(MaterialAnimItem item, int by)
    {
        ushort Shifted(ushort place) => place == None ? None : (ushort)(place + by);
        return new MaterialAnimItem
        {
            Name = item.Name, NameHash = item.NameHash, InfoIndex = item.InfoIndex, BaseDataList = item.BaseDataList, ParamAnimInfos = item.ParamAnimInfos, PatternAnimInfos = item.PatternAnimInfos,
            Curves = item.Curves, Constants = item.Constants, ShaderParamCurveIndex = Shifted(item.ShaderParamCurveIndex), TexturePatternCurveIndex = Shifted(item.TexturePatternCurveIndex),
            VisualConstantIndex = Shifted(item.VisualConstantIndex), VisualCurveIndex = item.VisualCurveIndex, BeginVisualConstantIndex = item.BeginVisualConstantIndex,
        };
    }

    private static bool IsConstant(Curve curve) => curve.Keys.Count == 1 && curve.Before == CurveWrap.Clamp && curve.After == CurveWrap.Clamp;

    private static void Params(MaterialAnimItem item, MaterialTrack track, MaterialAnimItem? old, bool switch2, IReadOnlyDictionary<ulong, string>? names)
    {
        Func<ParamAnimInfo, string> named = i => MaterialClipReader.Name(i.Name, i.NameHash, names);
        foreach (ParamTrack param in MaterialAnimWriter.InOrder(track.Params, p => p.Param, old?.ParamAnimInfos, named))
        {
            ParamAnimInfo? was = old?.ParamAnimInfos.FirstOrDefault(i => named(i) == param.Param);
            ParamCurve[] changing = [.. param.Curves.Where(c => !IsConstant(c.Curve)).OrderBy(c => c.Integer).ThenBy(c => c.Offset)];
            ParamCurve[] constant = [.. param.Curves.Where(c => IsConstant(c.Curve)).OrderBy(c => c.Offset)];
            item.ParamAnimInfos.Add(new ParamAnimInfo
            {
                Name = was?.Name ?? param.Param, NameHash = was?.NameHash ?? 0, SubBindIndex = None,
                BeginCurve = (ushort)item.Curves.Count, BeginConstant = (ushort)item.Constants.Count,
                IntCurveCount = (ushort)changing.Count(c => c.Integer), FloatCurveCount = (ushort)changing.Count(c => !c.Integer), ConstantCount = (ushort)constant.Length,
            });
            foreach (ParamCurve c in changing)
                item.Curves.Add(c.Integer ? CurveWriter.Whole(c.Curve, (uint)c.Offset, switch2) : CurveWriter.Float(c.Curve, (uint)c.Offset, switch2));
            foreach (ParamCurve c in constant)
            {
                float value = c.Curve.Keys[0].Value;
                item.Constants.Add(new AnimConstant((uint)c.Offset, c.Integer ? unchecked((uint)(int)MathF.Round(value)) : BitConverter.SingleToUInt32Bits(value)));
            }
        }
    }

    private static void Patterns(MaterialAnimItem item, MaterialTrack track, MaterialAnimItem? old, int[] textures, bool switch2, IReadOnlyDictionary<ulong, string>? names)
    {
        Func<PatternAnimInfo, string> named = i => MaterialClipReader.Name(i.Name, i.NameHash, names);
        foreach (PatternTrack pattern in MaterialAnimWriter.InOrder(track.Patterns, p => p.Sampler, old?.PatternAnimInfos, named))
        {
            PatternAnimInfo? was = old?.PatternAnimInfos.FirstOrDefault(i => named(i) == pattern.Sampler);
            Curve texture = pattern.Texture with { Keys = [.. pattern.Texture.Keys.Select(k => CurveKey.Smooth(k.Frame, Renumbered(textures, k.Value)))] };
            bool constant = IsConstant(texture);
            item.PatternAnimInfos.Add(new PatternAnimInfo
            {
                Name = was?.Name ?? pattern.Sampler, NameHash = was?.NameHash ?? 0, SubBindIndex = -1,
                CurveIndex = constant ? (short)-1 : (short)item.Curves.Count, BeginConstant = constant ? (ushort)item.Constants.Count : None,
            });
            if (constant) item.Constants.Add(new AnimConstant(0, (uint)(int)texture.Keys[0].Value));
            else item.Curves.Add(CurveWriter.Whole(texture, 0, switch2));
        }
    }

    private static int Renumbered(int[] textures, float number) =>
        textures[Math.Clamp((int)MathF.Round(number), 0, textures.Length - 1)];
}
