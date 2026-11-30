using BfresSharp.Model.Material;

namespace BfresStudio.Import.Tests;

public sealed class MaterialSettingsTests
{
    // A colour whose third word is a number no float arithmetic gives back, a texture matrix, a count and a flag word, a render info of each sort and one option.
    internal static Material Material()
    {
        Material material = new() { Name = "Mt", ShaderParamData = new byte[48] };
        Param("color", ShaderParamType.Float4, 0);
        Param("mtx", ShaderParamType.TexSrt, 16);
        Param("count", ShaderParamType.Int, 40);
        Param("flags", ShaderParamType.UInt, 44);
        ShaderParamValues.WriteInts(material, material.ShaderParams["color"], [BitConverter.SingleToInt32Bits(0.5f), 0, unchecked((int)0xFFC00001), 0], bigEndian: false);
        ShaderParamValues.WriteInts(material, material.ShaderParams["mtx"], [1, BitConverter.SingleToInt32Bits(2f)], bigEndian: false);
        ShaderParamValues.WriteInts(material, material.ShaderParams["flags"], [-1], bigEndian: false);
        Info("gsys_render_state_mode").SetValue(["opaque"]);
        Info("gsys_alpha_test_value").SetValue([0.5f]);
        Info("gsys_priority").SetValue([3]);
        material.ShaderAssign.ShaderOptions.Add("o_fog", "False");
        return material;

        void Param(string name, ShaderParamType type, ushort offset) => material.ShaderParams.Add(name, new ShaderParam { Name = name, Type = type, DataOffset = offset });
        RenderInfo Info(string name)
        {
            RenderInfo info = new() { Name = name };
            material.RenderInfos.Add(name, info);
            return info;
        }
    }

    private static MaterialSetting Parameter(Material material, string name) => MaterialSettings.Parameters(material, null).Single(p => p.Name == name);

    private static MaterialSetting Info(Material material, string name) => MaterialSettings.RenderInfos(material, null).Single(p => p.Name == name);

    [Fact]
    public void ParametersAreReadByWhatTheyHold()
    {
        Material material = Material();
        Assert.Equal([MaterialSettingKind.Float, MaterialSettingKind.TextureMatrix, MaterialSettingKind.Int, MaterialSettingKind.UInt], MaterialSettings.Parameters(material, null).Select(p => p.Kind));
        Assert.Equal([1, 2, 0, 0, 0, 0], Parameter(material, "mtx").Numbers);
        Assert.Equal(uint.MaxValue, Parameter(material, "flags").Numbers[0]);
        Assert.Equal(["opaque"], Info(material, "gsys_render_state_mode").Words);
        Assert.Equal([3], Info(material, "gsys_priority").Numbers);
    }

    [Fact]
    public void OnlyTheNumberThatDiffersIsWrittenAndTakingItBackRestoresTheBlock()
    {
        Material material = Material();
        byte[] before = [.. material.ShaderParamData];
        MaterialSetting colour = Parameter(material, "color");
        Action<bool> change = MaterialSettings.ChangeParameter(material, colour with { Numbers = [0.25, .. colour.Numbers.Skip(1)] }, null);
        Assert.Equal(before, material.ShaderParamData);
        change(true);
        Assert.Equal(0.25, Parameter(material, "color").Numbers[0]);
        Assert.Equal(before[4..], material.ShaderParamData[4..]);
        change(false);
        Assert.Equal(before, material.ShaderParamData);
    }

    [Fact]
    public void ATextureMatrixKeepsItsModeWholeAndWholeNumbersAreHeldToTheirRange()
    {
        Material material = Material();
        MaterialSetting matrix = Parameter(material, "mtx");
        MaterialSettings.ChangeParameter(material, matrix with { Numbers = [2, 4, 0, 0, 0, 0] }, null)(true);
        Assert.Equal([2, BitConverter.SingleToInt32Bits(4f)], ShaderParamValues.ReadInts(material, material.ShaderParams["mtx"], bigEndian: false)[..2]);
        MaterialSetting flags = Parameter(material, "flags"), count = Parameter(material, "count");
        MaterialSettings.ChangeParameter(material, flags with { Numbers = [uint.MaxValue - 1] }, null)(true);
        Assert.Equal(uint.MaxValue - 1, Parameter(material, "flags").Numbers[0]);
        Assert.Throws<InvalidOperationException>(() => MaterialSettings.ChangeParameter(material, flags with { Numbers = [-1] }, null));
        Assert.Throws<InvalidOperationException>(() => MaterialSettings.ChangeParameter(material, count with { Numbers = [1.5] }, null));
    }

    [Fact]
    public void RenderInfoAndOptionsChangeAndComeBack()
    {
        Material material = Material();
        Action<bool> value = MaterialSettings.ChangeRenderInfo(material, Info(material, "gsys_alpha_test_value") with { Numbers = [0.75] }, null);
        Action<bool> word = MaterialSettings.ChangeWord(material, "gsys_render_state_mode", "mask", null);
        Action<bool> option = MaterialSettings.ChangeOption(material, "o_fog", "True", null);
        foreach (Action<bool> step in new[] { value, word, option }) step(true);
        Assert.Equal((0.75f, "mask", "True"), (material.RenderInfos["gsys_alpha_test_value"].Floats[0], material.RenderInfos["gsys_render_state_mode"].Strings[0], material.ShaderAssign.ShaderOptions["o_fog"]));
        foreach (Action<bool> step in new[] { value, word, option }) step(false);
        Assert.Equal((0.5f, "opaque", "False"), (material.RenderInfos["gsys_alpha_test_value"].Floats[0], material.RenderInfos["gsys_render_state_mode"].Strings[0], material.ShaderAssign.ShaderOptions["o_fog"]));
    }

    [Fact]
    public void AChangeThatDoesNotFitIsRefused()
    {
        Material material = Material();
        MaterialSetting mode = Info(material, "gsys_render_state_mode");
        Assert.Throws<InvalidOperationException>(() => MaterialSettings.ChangeRenderInfo(material, mode, null));
        Assert.Throws<InvalidOperationException>(() => MaterialSettings.ChangeRenderInfo(material, mode with { Words = ["a", "b"] }, null));
        Assert.Throws<InvalidOperationException>(() => MaterialSettings.ChangeRenderInfo(material, mode with { Words = [" "] }, null));
        Assert.Throws<InvalidOperationException>(() => MaterialSettings.ChangeWord(material, "gsys_priority", "mask", null));
        Assert.Throws<InvalidOperationException>(() => MaterialSettings.ChangeOption(material, "o_missing", "1", null));
        Assert.Throws<InvalidOperationException>(() => MaterialSettings.ChangeParameter(material, mode with { Name = "missing" }, null));
    }
}
