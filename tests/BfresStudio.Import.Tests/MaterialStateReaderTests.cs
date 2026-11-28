using System.Numerics;
using BfresSharp.Model.Material;

namespace BfresStudio.Import.Tests;

public sealed class MaterialStateReaderTests
{
    private static Material Material(params (string Name, string Value)[] infos)
    {
        Material material = new() { Name = "Mt" };
        foreach (var (name, value) in infos)
        {
            RenderInfo info = new() { Name = name };
            info.SetValue([value]);
            material.RenderInfos.Add(name, info);
        }

        return material;
    }

    [Theory]
    [InlineData("translucent", "color", "one_minus_src_alpha", MaterialBlend.Alpha)]
    [InlineData("custom", "color", "one", MaterialBlend.Additive)]
    [InlineData("custom", "none", "one", MaterialBlend.Opaque)]
    [InlineData("opaque", "color", "one_minus_src_alpha", MaterialBlend.Opaque)]
    public void TheRenderInfoSaysHowAMaterialIsBlended(string mode, string blend, string destination, MaterialBlend expected) =>
        Assert.Equal(expected, MaterialStateReader.BlendOf(Material(("gsys_render_state_mode", mode), ("gsys_render_state_blend_mode", blend), ("gsys_color_blend_rgb_dst_func", destination)), null));

    [Fact]
    public void ATextureMatrixIsReadAsItsScaleAndShiftWithItsTurnApart()
    {
        float[] stored = [0, 2, 3, 1.5f, 0.25f, 0.5f];
        Material material = Material();
        material.ShaderParamData = new byte[stored.Length * 4];
        ShaderParam param = new() { Name = "ns_tex_mtx0", Type = ShaderParamType.TexSrt, DataOffset = 0 };
        material.ShaderParams.Add(param.Name, param);
        ShaderParamValues.WriteFloats(material, param, stored, bigEndian: false);
        Assert.Equal([new KeyValuePair<string, Vector4>("ns_tex_mtx0", new Vector4(2, 3, 0.25f, 0.5f))], MaterialStateReader.ParamsOf(material, null));
        Assert.Equal([new KeyValuePair<string, float>("ns_tex_mtx0", 1.5f)], MaterialStateReader.TurnsOf(material, null));
    }
}
