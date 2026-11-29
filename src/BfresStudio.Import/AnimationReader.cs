using System.Numerics;
using BfresSharp;
using BfresSharp.Model;
using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>Reads the animations a BFRES file holds into the studio's clips.</summary>
/// <remarks>
/// Skeletal animations are read. A bone turns by a quaternion where its animation says all do, or, in a Switch 2 animation that mixes the two, where the bone's own flags say so; otherwise by angles about
/// X, Y and Z. Curves that cannot be read are counted on the clip.
/// </remarks>
public static class AnimationReader
{
    private const uint BaseScale = 1 << 3, BaseRotation = 1 << 4, BasePosition = 1 << 5, BoneQuaternion = 1 << 20, Compensate = 1 << 23;
    // The clip's rotation setting, bits 12 to 14: quaternions for every bone, or Switch 2's choice for each bone by the bone's flags.
    private const uint RotationMask = 0b111 << 12, Quaternions = 0, PerBone = 2 << 12;

    public static AnimationFile Read(string path, IEnumerable<string> romfsPaths) => Read(ModelFiles.ReadBytes(path, romfsPaths), path);

    public static AnimationFile Read(byte[] bytes, string path)
    {
        try { return new AnimationFile(path, Clips(BfresFile.Read(bytes))); }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new InvalidDataException($"{Path.GetFileName(path)} could not be read for animations: {e.Message}", e); }
    }

    internal static List<AnimationClip> Clips(ResFile file) => [.. file.SkeletalAnims.Values.Select(Skeletal)];

    private static AnimationClip Skeletal(SkeletalAnim anim)
    {
        int unread = 0;
        BoneTrack[] tracks = new BoneTrack[anim.BoneAnims.Count];
        for (int i = 0; i < tracks.Length; i++) tracks[i] = Track(anim.Flags & RotationMask, anim.BoneAnims[i], ref unread);
        return new SkeletalClip(anim.Name, anim.FrameCount, anim.Loop, tracks) { Unread = unread };
    }

    private static BoneTrack Track(uint rotation, BoneAnim bone, ref int unread)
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
            else if (ChannelAt(curve.AnimDataOffset) is { } channel && CurveReader.Floats(curve) is { } values) channels.Add(new ChannelCurve(channel, values));
            else unread++;
        }

        return new BoneTrack(bone.Name, quaternion, (bone.Flags & Compensate) != 0, scale, turn, position, channels, turning);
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
