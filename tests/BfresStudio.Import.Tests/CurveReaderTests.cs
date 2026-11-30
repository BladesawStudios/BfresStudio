using BfresSharp.Model.Animation;

namespace BfresStudio.Import.Tests;

public sealed class CurveReaderTests
{
    private static AnimCurve Curve(AnimCurveType type, AnimCurveKeyType key, params float[] frames) => new() { CurveType = type, KeyType = key, Frames = frames };

    private static float[] At(AnimCurve curve, params float[] frames)
    {
        Curve read = CurveReader.Values(curve)!;
        return [.. frames.Select(read.At)];
    }

    [Fact]
    public void AWholeNumberAddsItsKeyToTheOffsetsBits()
    {
        AnimCurve curve = Curve(AnimCurveType.StepInt, AnimCurveKeyType.SByte, 0, 2, 4);
        (curve.Offset, curve.Keys) = (BitConverter.Int32BitsToSingle(1), [-1, 0, 1]);
        Assert.Equal([0f, 0f, 1f, 2f], At(curve, 0, 1, 2, 4));
        Assert.True(CurveReader.IsWhole(curve));
    }

    [Fact]
    public void YesAndNoAreReadAsOneAndNought()
    {
        AnimCurve curve = Curve(AnimCurveType.StepBool, AnimCurveKeyType.Single, 0, 3);
        curve.BoolKeys = [true, false];
        Assert.Equal([1f, 1f, 0f], At(curve, 0, 2, 3));
    }

    [Fact]
    public void PackedYesAndNoTakeABitEachFromTheLowest()
    {
        AnimCurve curve = Curve(AnimCurveType.StepBool, AnimCurveKeyType.SByte, 0, 1);
        (curve.Flags, curve.CompressedKeyData) = ((ushort)(curve.Flags | AnimCurve.CompressedFlag), [0b10]);
        Assert.Equal([0f, 1f], At(curve, 0, 1));
    }

    [Fact]
    public void PackedNumbersAreSpreadByScaleAndOffset()
    {
        AnimCurve curve = Curve(AnimCurveType.StepInt, AnimCurveKeyType.SByte, 0, 1, 2);
        (curve.Flags, curve.CompressedKeyData, curve.Scale, curve.Offset) = ((ushort)(curve.Flags | AnimCurve.CompressedFlag), [0x00, 0x40, 0x80], 1f / 64f, 3f);
        Assert.Equal([3f, 4f, 5f], At(curve, 0, 1, 2));
    }

    [Fact]
    public void PackedStraightCurvesRunBetweenTheirKeys()
    {
        AnimCurve curve = Curve(AnimCurveType.Linear, AnimCurveKeyType.SByte, 0, 2);
        (curve.Flags, curve.CompressedKeyData, curve.Scale) = ((ushort)(curve.Flags | AnimCurve.CompressedFlag), [0xFF, 0x00], 1f / 255f);
        Assert.Equal([1f, 0.5f, 0f], At(curve, 0, 1, 2));
    }

    [Fact]
    public void FramesCountedInStepsRunFromTheFirstByTheHeadersLength()
    {
        AnimCurve curve = Curve(AnimCurveType.StepBool, AnimCurveKeyType.Single, 0, 148);
        (curve.Flags, curve.FrameType, curve.StartFrame, curve.CompressedHeaderWord) = ((ushort)(curve.Flags | 0x400), AnimCurveFrameType.Byte, 4, BitConverter.SingleToUInt32Bits(2f));
        curve.BoolKeys = [true, false];
        Assert.Equal([4f, 300f], CurveReader.Values(curve)!.Keys.Select(k => k.Frame));
    }

    [Fact]
    public void APackedCurveThatIsTooShortIsNotRead()
    {
        AnimCurve curve = Curve(AnimCurveType.Linear, AnimCurveKeyType.SByte, 0, 1, 2);
        (curve.Flags, curve.CompressedKeyData) = ((ushort)(curve.Flags | AnimCurve.CompressedFlag), [0]);
        Assert.Null(CurveReader.Values(curve));
    }

    [Fact]
    public void WhatNoParameterOrPatternClaimsSaysWhetherAMaterialIsDrawn()
    {
        AnimCurve seen = Curve(AnimCurveType.StepBool, AnimCurveKeyType.Single, 0, 1);
        seen.BoolKeys = [false, true];
        MaterialAnimItem item = new() { Name = "Mt", Curves = [seen], Constants = [new AnimConstant(0, 2)] };
        item.PatternAnimInfos.Add(new PatternAnimInfo { Name = "_a0", CurveIndex = -1, BeginConstant = 0 });
        MaterialAnim anim = new() { Name = "a", FrameCount = 1, Items = [item], TextureNames = ["x", "y", "z"] };
        MaterialClip clip = MaterialClipReader.Read(anim, null);
        MaterialTrack track = Assert.Single(clip.Tracks);
        Assert.Equal(2f, Assert.Single(track.Patterns).Texture.At(0));
        Assert.False(track.Visibility!.IsOn(0));
        Assert.True(track.Visibility.IsOn(1));
        Assert.Equal(ClipKind.Material, clip.Kind);
    }

    [Fact]
    public void ATextureMatrixModeIsAConstantWholeNumber()
    {
        MaterialAnimItem item = new() { Name = "Mt", Constants = [new AnimConstant(0, 1), new AnimConstant(4, BitConverter.SingleToUInt32Bits(2f))] };
        item.ParamAnimInfos.Add(new ParamAnimInfo { Name = "tex_srt0", ConstantCount = 2 });
        MaterialClip clip = MaterialClipReader.Read(new MaterialAnim { Name = "a", Items = [item] }, null);
        ParamTrack param = Assert.Single(Assert.Single(clip.Tracks).Params);
        Assert.Equal([1f, 2f], param.Curves.Select(c => c.Curve.At(0)));
        Assert.Equal([true, false], param.Curves.Select(c => c.Integer));
    }
}
