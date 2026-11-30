using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>Reads a BFRES material animation into the studio's clip.</summary>
/// <remarks>
/// For each material the file's entry names the curves and constants that drive each shader parameter, and the curve or constant that picks each sampler's texture; whatever neither claims says whether the
/// material is drawn. A constant is read as a whole number where it is a texture matrix's mode, a texture's number or a yes or no, and as a float otherwise. Curves that cannot be read are counted on the clip.
/// </remarks>
internal static class MaterialClipReader
{
    public static MaterialClip Read(MaterialAnim anim, IReadOnlyDictionary<ulong, string>? names)
    {
        int unread = 0;
        MaterialTrack[] tracks = new MaterialTrack[anim.Items.Count];
        for (int i = 0; i < tracks.Length; i++) tracks[i] = Track(anim.Items[i], names, ref unread);

        return new MaterialClip(BfresImporter.Named(anim.Name, names), anim.FrameCount, anim.Loop, tracks) { Unread = unread, Textures = [.. anim.TextureNames] };
    }

    internal static MaterialTrack Track(MaterialAnimItem item, IReadOnlyDictionary<ulong, string>? names, ref int unread)
    {
        ParamTrack[] parameters = new ParamTrack[item.ParamAnimInfos.Count];
        for (int p = 0; p < parameters.Length; p++) parameters[p] = Param(item, item.ParamAnimInfos[p], names, ref unread);
        return new MaterialTrack(Name(item.Name, item.NameHash, names), parameters, Patterns(item, names, ref unread), Visibility(item, ref unread));
    }

    // A file may leave a name out and give its hash instead.
    internal static string Name(string name, ulong hash, IReadOnlyDictionary<ulong, string>? names) =>
        name.Length == 0 && names?.GetValueOrDefault(hash) is { } known ? known : BfresImporter.Named(name, names);

    internal static bool IsMatrix(MaterialAnimItem item, ParamAnimInfo info, IReadOnlyDictionary<ulong, string>? names) =>
        ClipKinds.IsTextureMatrix(Name(info.Name, info.NameHash, names),
            Curves(item, info).Select(c => (int)c.AnimDataOffset).Concat(Constants(item, info).Select(c => (int)c.AnimDataOffset)));

    private static IEnumerable<AnimCurve> Curves(MaterialAnimItem item, ParamAnimInfo info) => item.Curves.Skip(info.BeginCurve).Take(info.FloatCurveCount + info.IntCurveCount);

    private static IEnumerable<AnimConstant> Constants(MaterialAnimItem item, ParamAnimInfo info) => item.Constants.Skip(info.BeginConstant).Take(info.ConstantCount);

    private static ParamTrack Param(MaterialAnimItem item, ParamAnimInfo info, IReadOnlyDictionary<ulong, string>? names, ref int unread)
    {
        string name = Name(info.Name, info.NameHash, names);
        bool matrix = IsMatrix(item, info, names);
        List<ParamCurve> read = [];
        foreach (AnimCurve curve in Curves(item, info))
        {
            if (CurveReader.Values(curve) is { } values) read.Add(new ParamCurve((int)curve.AnimDataOffset, values, CurveReader.IsWhole(curve)));
            else unread++;
        }

        foreach (AnimConstant constant in Constants(item, info))
        {
            bool whole = matrix && constant.AnimDataOffset == 0;
            read.Add(new ParamCurve((int)constant.AnimDataOffset, Curve.Constant(whole ? constant.AsInt32 : constant.AsSingle), whole));
        }

        return new ParamTrack(name, [.. read.OrderBy(c => c.Offset)]);
    }

    private static PatternTrack[] Patterns(MaterialAnimItem item, IReadOnlyDictionary<ulong, string>? names, ref int unread)
    {
        List<PatternTrack> tracks = [];
        foreach (PatternAnimInfo info in item.PatternAnimInfos)
        {
            Curve? texture = info.CurveIndex >= 0
                ? info.CurveIndex < item.Curves.Count ? CurveReader.Values(item.Curves[info.CurveIndex]) : null
                : info.BeginConstant < item.Constants.Count ? Curve.Constant(item.Constants[info.BeginConstant].AsInt32) : null;
            if (texture is null) unread++;
            else tracks.Add(new PatternTrack(Name(info.Name, info.NameHash, names), texture));
        }

        return [.. tracks];
    }

    private static Curve? Visibility(MaterialAnimItem item, ref int unread)
    {
        if (item.VisualCount == 0) return null;
        HashSet<int> curves = [.. item.ParamAnimInfos.SelectMany(p => Enumerable.Range(p.BeginCurve, p.FloatCurveCount + p.IntCurveCount))];
        curves.UnionWith(item.PatternAnimInfos.Where(p => p.CurveIndex >= 0).Select(p => (int)p.CurveIndex));
        for (int i = 0; i < item.Curves.Count; i++)
        {
            if (curves.Contains(i)) continue;
            Curve? read = CurveReader.Values(item.Curves[i]);
            if (read is null) unread++;
            return read;
        }

        HashSet<int> constants = [.. item.ParamAnimInfos.SelectMany(p => Enumerable.Range(p.BeginConstant, p.ConstantCount))];
        constants.UnionWith(item.PatternAnimInfos.Where(p => p.CurveIndex < 0).Select(p => (int)p.BeginConstant));
        for (int i = 0; i < item.Constants.Count; i++)
            if (!constants.Contains(i)) return Curve.Constant(item.Constants[i].AsInt32 != 0 ? 1f : 0f);
        return null;
    }
}
