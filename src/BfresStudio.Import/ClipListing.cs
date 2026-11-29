using BfresSharp.Model;
using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>Says what clips a BFRES file holds without reading their curves: each one's name, length, kind and the bones or materials it moves.</summary>
/// <remarks>
/// A listing of a whole game needs no more than this, and decoding every curve would take several times as long as opening the files. It names and orders the clips as <see cref="AnimationReader"/> does,
/// and judges a material clip's kind by the same rules.
/// </remarks>
internal static class ClipListing
{
    public static IEnumerable<(string Name, int Frames, bool Loop, ClipKind Kind, IEnumerable<string> Targets)> Of(ResFile file, IReadOnlyDictionary<ulong, string>? names) =>
    [
        .. file.SkeletalAnims.Values.Select(a => (BfresImporter.Named(a.Name, names), a.FrameCount, a.Loop, ClipKind.Skeletal, a.BoneAnims.Select(b => BfresImporter.Named(b.Name, names)))),
        .. file.MaterialAnims.Values.Select(a => (BfresImporter.Named(a.Name, names), a.FrameCount, a.Loop, Kind(a, names), a.Items.Select(i => MaterialClipReader.Name(i.Name, i.NameHash, names)))),
        .. file.VisibilityAnims.Values.Select(a => (BfresImporter.Named(a.Name, names), a.FrameCount, a.Loop, ClipKind.BoneVisibility, a.Names.Select(n => BfresImporter.Named(n, names)))),
    ];

    private static ClipKind Kind(MaterialAnim anim, IReadOnlyDictionary<ulong, string>? names)
    {
        bool[] matrices = [.. anim.Items.SelectMany(item => item.ParamAnimInfos.Select(p => MaterialClipReader.IsMatrix(item, p, names)))];
        return ClipKinds.OfMaterial(matrices.Contains(false), matrices.Contains(true), anim.Items.Any(i => i.PatternAnimInfos.Count > 0), anim.Items.Any(i => i.VisualCount > 0));
    }
}
