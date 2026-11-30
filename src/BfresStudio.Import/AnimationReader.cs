using System.Numerics;
using BfresSharp;
using BfresSharp.Model;
using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>Reads the animations a BFRES file holds into the studio's clips.</summary>
/// <remarks>
/// Skeletal, material and bone visibility animations are read, the material ones by <see cref="MaterialClipReader"/>. A bone turns by a quaternion where its animation says all do, or, in a Switch 2
/// animation that mixes the two, where the bone's own flags say so; otherwise by angles about X, Y and Z. Names a file gives as hashes are looked up in the game's table. A material clip carries the
/// pictures of the textures it swaps to that the model it is read for does not have. Curves that cannot be read are counted on the clip.
/// </remarks>
public static class AnimationReader
{
    private const uint BaseScale = 1 << 3, BaseRotation = 1 << 4, BasePosition = 1 << 5, BoneQuaternion = 1 << 20, Compensate = 1 << 23;
    // The clip's rotation setting, bits 12 to 14: quaternions for every bone, or Switch 2's choice for each bone by the bone's flags.
    private const uint RotationMask = 0b111 << 12, Quaternions = 0, PerBone = 2 << 12;

    // The clips of a file, read for a model where one is given: its textures are the ones looked for, in the places its own are.
    public static AnimationFile Read(string path, IEnumerable<string> romfsPaths, ModelDocument? model = null)
    {
        IReadOnlyList<string> folders = [.. romfsPaths];
        byte[] bytes = ModelFiles.ReadBytes(path, folders);
        if (GameFolders.For(path, bytes, folders) is not { } romfs) return Read(bytes, path);
        using TextureSources sources = new(model?.Path ?? path, romfs, folders);
        HashSet<string> have = [.. model?.Images?.Select(i => i.Name) ?? []];
        return Read(bytes, path, sources.Names, sources.Find, have);
    }

    public static AnimationFile Read(byte[] bytes, string path, IReadOnlyDictionary<ulong, string>? names = null, Func<string, byte[]?>? textures = null, IReadOnlySet<string>? have = null)
    {
        try
        {
            ResFile file = BfresFile.Read(bytes);
            return new AnimationFile(path, WithPictures(Clips(file, names), file, textures, have));
        }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new InvalidDataException($"{Path.GetFileName(path)} could not be read for animations: {e.Message}", e); }
    }

    internal static List<AnimationClip> Clips(ResFile file, IReadOnlyDictionary<ulong, string>? names) =>
    [
        .. file.SkeletalAnims.Values.Select(a => Skeletal(a, names)),
        .. file.MaterialAnims.Values.Select(a => MaterialClipReader.Read(a, names)),
        .. file.VisibilityAnims.Values.Select(a => Visibility(a, names)),
    ];

    private static List<AnimationClip> WithPictures(List<AnimationClip> clips, ResFile file, Func<string, byte[]?>? textures, IReadOnlySet<string>? have)
    {
        HashSet<string> wanted = [.. clips.OfType<MaterialClip>().SelectMany(c => c.Textures).Where(t => t.Length > 0 && have?.Contains(t) != true)];
        if (wanted.Count == 0) return clips;
        Dictionary<string, TextureImage> images = TextureLoader.Load(file, wanted, textures).Images.ToDictionary(i => i.Name);
        return [.. clips.Select(c => c is MaterialClip material ? material with { Images = [.. material.Textures.Distinct().Where(images.ContainsKey).Select(t => images[t])] } : c)];
    }

    internal static AnimationClip Visibility(VisibilityAnim anim, IReadOnlyDictionary<ulong, string>? names)
    {
        // A bone with no curve of its own keeps the value the file starts it with; a curve says which bone it drives by its place in the list.
        Curve[] curves = [.. anim.Names.Select((_, i) => Curve.Constant(i >= anim.BaseData.Length || anim.BaseData[i] ? 1f : 0f))];
        int unread = 0;
        foreach (AnimCurve curve in anim.Curves)
        {
            if (curve.AnimDataOffset < curves.Length && CurveReader.Values(curve) is { } values) curves[curve.AnimDataOffset] = values;
            else unread++;
        }

        BoneVisibilityTrack[] tracks = [.. anim.Names.Select((n, i) => new BoneVisibilityTrack(BfresImporter.Named(n, names), curves[i]))];
        return new VisibilityClip(BfresImporter.Named(anim.Name, names), anim.FrameCount, anim.Loop, tracks) { Unread = unread };
    }

    internal static AnimationClip Skeletal(SkeletalAnim anim, IReadOnlyDictionary<ulong, string>? names)
    {
        int unread = 0;
        BoneTrack[] tracks = new BoneTrack[anim.BoneAnims.Count];
        for (int i = 0; i < tracks.Length; i++) tracks[i] = Track(anim.Flags & RotationMask, anim.BoneAnims[i], names, ref unread);
        return new SkeletalClip(BfresImporter.Named(anim.Name, names), anim.FrameCount, anim.Loop, tracks) { Unread = unread };
    }

    // rotation is the animation's setting of how its bones turn.
    internal static BoneTrack Track(uint rotation, BoneAnim bone, IReadOnlyDictionary<ulong, string>? names, ref int unread)
    {
        bool quaternion = rotation == Quaternions || (rotation == PerBone && (bone.Flags & BoneQuaternion) != 0);
        Vector3? scale = (bone.Flags & BaseScale) != 0 ? bone.BaseData?.Scale : null;
        Vector4? turn = (bone.Flags & BaseRotation) != 0 ? bone.BaseData?.Rotate : null;
        Vector3? position = (bone.Flags & BasePosition) != 0 ? bone.BaseData?.Translate : null;
        List<ChannelCurve> channels = [];
        RotationCurve? turning = null;
        foreach (AnimCurve curve in bone.Curves)
        {
            if (CurveReader.Rotation(curve) is { } whole) turning = whole;
            else if (ChannelAt(curve.AnimDataOffset) is { } channel && CurveReader.Values(curve) is { } values) channels.Add(new ChannelCurve(channel, values));
            else unread++;
        }

        return new BoneTrack(BfresImporter.Named(bone.Name, names), quaternion, (bone.Flags & Compensate) != 0, scale, turn, position, channels, turning);
    }

    // The number a curve drives, by its byte offset in the file's record of a bone's transform.
    private static BoneChannel? ChannelAt(uint offset) => offset switch
    {
        4 => BoneChannel.ScaleX, 8 => BoneChannel.ScaleY, 12 => BoneChannel.ScaleZ,
        16 => BoneChannel.PositionX, 20 => BoneChannel.PositionY, 24 => BoneChannel.PositionZ,
        32 => BoneChannel.RotationX, 36 => BoneChannel.RotationY, 40 => BoneChannel.RotationZ, 44 => BoneChannel.RotationW,
        _ => null,
    };
}
