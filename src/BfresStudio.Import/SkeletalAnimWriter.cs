using System.Numerics;
using BfresSharp.Model.Animation;

namespace BfresStudio.Import;

/// <summary>Makes a file's skeletal animation of a skeletal clip.</summary>
/// <remarks>
/// Where it takes the place of one, bones that one had keep their order and names, and its path, user data and rotation form are kept. A bone turns by angles unless the animation stores quaternions for
/// every bone and the clip still has only quaternions, or, on Switch 2, the bone's track is a quaternion, which the bone's flags then say. A bone that one moved just as the clip does keeps its stored
/// curves.
/// </remarks>
internal static class SkeletalAnimWriter
{
    private const uint ScaleBase = 1 << 3, RotationBase = 1 << 4, PositionBase = 1 << 5, CurveBits = 0xFFC0, QuaternionBone = 1 << 20, TransformBits = 0x0F800000;
    private const uint Compensate = 1 << 23, ScaleUniform = 1 << 24, ScaleVolumeOne = 1 << 25, RotateZero = 1 << 26, TranslateZero = 1 << 27;
    private const uint Baked = 1, Looping = 4, RotationMask = 0b111 << 12, Quaternions = 0, Angles = 1 << 12, PerBone = 2 << 12;
    // The bit of a bone's flags that says one curve turns it with all four numbers of a quaternion.
    private const int TurnBit = 12;

    // scaling is how the skeleton the clip was made for scales, which an animation that replaces none states.
    public static SkeletalAnim Write(SkeletalClip clip, SkeletalAnim? old, BoneScaling scaling, bool switch2, IReadOnlyDictionary<ulong, string>? names)
    {
        uint mode = Mode(clip, old, switch2);
        List<BoneAnim> before = old?.BoneAnims ?? [];
        Dictionary<string, int> places = new(StringComparer.Ordinal);
        for (int i = 0; i < before.Count; i++) places.TryAdd(BfresImporter.Named(before[i].Name, names), i);
        List<BoneAnim> bones = [];
        foreach (BoneTrack track in clip.Tracks.OrderBy(t => places.GetValueOrDefault(t.Bone, int.MaxValue)))
        {
            BoneAnim? was = places.TryGetValue(track.Bone, out int at) ? before[at] : null;
            bool stays = was is not null && old!.FrameCount == clip.FrameCount && (old.Flags & RotationMask) == mode && Holds(was, track, mode, names);
            BoneAnim bone = stays ? Copy(was!) : Bone(track, was, mode, clip.FrameCount, switch2);
            bone.BeginCurve = bones.Sum(b => b.Curves.Count);
            bones.Add(bone);
        }

        uint kept = old is null ? (uint)scaling << 8 : old.Flags & ~(RotationMask | Baked | Looping);
        return new SkeletalAnim
        {
            Name = old?.Name ?? clip.Name, Path = old?.Path ?? "", Flags = kept | mode | (clip.Loop ? Looping : 0), FrameCount = clip.FrameCount, BoneAnims = bones,
            // A size stated larger than the curves need is kept.
            BakedSize = Math.Max(old?.BakedSize ?? 0, (uint)bones.Sum(b => b.Curves.Sum(c => (4 * (long)(c.EndFrame - c.StartFrame) + 32 + 7) & ~7L))),
            BindIndices = [.. Enumerable.Repeat(ushort.MaxValue, bones.Count)], UserData = old?.UserData ?? new(),
        };
    }

    private static bool Holds(BoneAnim stored, BoneTrack track, uint mode, IReadOnlyDictionary<ulong, string>? names)
    {
        int unread = 0;
        return ClipMatch.Same(AnimationReader.Track(mode, stored, names, ref unread), track);
    }

    // The same stored bone, to be given its place among the new animation's curves without touching the old one's.
    private static BoneAnim Copy(BoneAnim bone) => new()
    {
        Name = bone.Name, Flags = bone.Flags, BeginRotate = bone.BeginRotate, BeginTranslate = bone.BeginTranslate, BeginBaseTranslate = bone.BeginBaseTranslate,
        BaseData = bone.BaseData, Curves = bone.Curves, Reserved = bone.Reserved,
    };

    private static uint Mode(SkeletalClip clip, SkeletalAnim? old, bool switch2)
    {
        uint? before = old?.Flags & RotationMask;
        if (switch2) return before == PerBone || clip.Tracks.Any(t => t.Quaternion) ? PerBone : Angles;
        return before == Quaternions && clip.Tracks.All(t => t.Quaternion && t.Turn is null) ? Quaternions : Angles;
    }

    private static BoneAnim Bone(BoneTrack track, BoneAnim? old, uint mode, int frameCount, bool switch2)
    {
        if (mode == Angles) track = BoneTurns.ToAngles(track, frameCount);
        else if (mode == PerBone && (track.Quaternion || track.Turn is not null)) track = BoneTurns.ToQuaternion(track, frameCount);
        bool quaternion = mode != Angles && track.Quaternion;
        BoneAnim bone = new() { Name = old?.Name ?? track.Bone, Curves = Curves(track, switch2) };
        uint flags = (old?.Flags ?? 0) & ~(ScaleBase | RotationBase | PositionBase | CurveBits | QuaternionBone | TransformBits);
        flags |= (track.Scale is null ? 0 : ScaleBase) | (track.Rotation is null ? 0 : RotationBase) | (track.Position is null ? 0 : PositionBase);
        bool turned = quaternion && track.Turn is { Keys.Count: > 0 };
        foreach (AnimCurve curve in bone.Curves) flags |= 1u << (turned && curve.AnimDataOffset == Offset(BoneChannel.RotationX) ? TurnBit : Bit(curve.AnimDataOffset));
        if (mode == PerBone && quaternion) flags |= QuaternionBone;
        bone.Flags = flags | Transform(track, quaternion, mode == PerBone && quaternion);
        // The begin numbers count the base values as the file's bones are laid out: a rotation takes four where any is stored. A quaternion of a bone that says so for itself counts as one before the position.
        int scale = track.Scale is null ? 0 : 3, rotation = track.Rotation is null ? 0 : !quaternion ? 3 : mode == PerBone ? 1 : 4;
        bone.BeginRotate = (byte)scale;
        bone.BeginTranslate = (byte)(scale + rotation);
        bone.BeginBaseTranslate = (byte)(scale + (track.Rotation is null ? 0 : 4));
        if (track.Scale is not null || track.Rotation is not null || track.Position is not null)
            bone.BaseData = new BoneAnimData { Scale = track.Scale ?? Vector3.One, Rotate = track.Rotation ?? new Vector4(0f, 0f, 0f, 1f), Translate = track.Position ?? Vector3.Zero };
        return bone;
    }

    // Scale, then rotation, then position.
    private static List<AnimCurve> Curves(BoneTrack track, bool switch2)
    {
        List<AnimCurve> curves = [.. track.Channels.Select(c => CurveWriter.Float(c.Curve, Offset(c.Channel), switch2))];
        if (track.Turn is { Keys.Count: > 0 } turn) curves.Add(CurveWriter.Rotation(turn, Offset(BoneChannel.RotationX)));
        return [.. curves.OrderBy(c => Order(c.AnimDataOffset))];
    }

    private static int Order(uint offset) => offset < 16 ? (int)offset : offset >= 32 ? (int)offset - 16 : (int)offset + 32;

    // The byte of a bone's transform a channel's number sits at, in the file's record of it.
    private static uint Offset(BoneChannel channel) => channel switch
    {
        <= BoneChannel.ScaleZ => 4 + 4 * (uint)(channel - BoneChannel.ScaleX),
        <= BoneChannel.PositionZ => 16 + 4 * (uint)(channel - BoneChannel.PositionX),
        _ => 32 + 4 * (uint)(channel - BoneChannel.RotationX),
    };

    // The bit of a bone's flags that says a number has a curve.
    private static int Bit(uint offset) => offset switch { < 16 => 5 + (int)offset / 4, < 32 => 9 + (int)offset / 4, _ => 1 + (int)offset / 4 };

    // What the flags say of a bone's transform as a whole, which lets the game leave work out. The games never say a bone with a quaternion of its own is unturned.
    private static uint Transform(BoneTrack track, bool quaternion, bool own)
    {
        bool Driven(BoneChannel from, BoneChannel to) => track.Channels.Any(c => c.Channel >= from && c.Channel <= to);
        uint flags = track.Compensate ? Compensate : 0;
        if (track.Scale is { } s && !Driven(BoneChannel.ScaleX, BoneChannel.ScaleZ) && s.X == s.Y && s.Y == s.Z) flags |= s.X == 1f ? ScaleUniform | ScaleVolumeOne : ScaleUniform;
        if (!own && track.Rotation is { } r && track.Turn is null && !Driven(BoneChannel.RotationX, BoneChannel.RotationW)
            && r.X == 0f && r.Y == 0f && r.Z == 0f && (!quaternion || r.W == 1f)) flags |= RotateZero;
        if (track.Position == Vector3.Zero && !Driven(BoneChannel.PositionX, BoneChannel.PositionZ)) flags |= TranslateZero;
        return flags;
    }
}
