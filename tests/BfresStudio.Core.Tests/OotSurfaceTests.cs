using System.Globalization;
using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class OotSurfaceTests
{
    // The samplers, assignments and options are given as "name=value" pairs.
    private static MaterialData Material(string textures, string assigns = "", string options = "", params (string Name, float X, float Y, float Z, float W)[] values)
    {
        static List<KeyValuePair<string, string>> Pairs(string text) =>
            [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=', 2)).Select(p => new KeyValuePair<string, string>(p[0], p[1]))];

        return new MaterialData("Mt", "Model", "model", Pairs(options), [.. Pairs(textures).Select(p => new MaterialTexture(p.Key, p.Value))], 0, 0,
            SamplerAssigns: Pairs(assigns), Params: [.. values.Select(v => new KeyValuePair<string, Vector4>(v.Name, new Vector4(v.X, v.Y, v.Z, v.W)))]);
    }

    private const string Plain = "_a0=A_Alb _n0=A_Nrm _rgh0=A_Rgh _mt0=A_Mtl _ao0=A_AO";
    private const string PlainAssigns = "_a0=_a0 _n0=_n0 _r0=_rgh0 _m0=_mt0 _n1=_ao0";

    [Fact]
    public void EachPartIsReadFromItsSlot()
    {
        Surface surface = OotSurface.Read(Material(Plain, PlainAssigns, "ns_enable_normal_map=True ns_enable_metalness=True ns_enable_ao=True"))!;
        Assert.Equal(new SurfaceMap("A_Alb"), surface.Albedo);
        Assert.Equal(new SurfaceMap("A_Nrm"), surface.Normal);
        Assert.Equal(new SurfaceMap("A_Rgh"), surface.Roughness);
        Assert.Equal(new SurfaceMap("A_Mtl"), surface.Metal);
        Assert.Equal(new SurfaceMap("A_AO"), surface.Occlusion);
        Assert.Equal(new SurfaceMap("A_Alb", 3), surface.Opacity);
        Assert.Null(surface.DetailNormal);
        Assert.Null(surface.Glow);
    }

    [Fact]
    public void PartsThatAreNotTurnedOnAreLeftOut()
    {
        Surface surface = OotSurface.Read(Material(Plain, PlainAssigns))!;
        Assert.Null(surface.Normal);
        Assert.Null(surface.Metal);
        Assert.Null(surface.Occlusion);
    }

    // The combined maps hold roughness in red whatever the channel option says, and occlusion in green.
    [Fact]
    public void ACombinedMapFeedsRoughnessAndOcclusion()
    {
        Surface surface = OotSurface.Read(Material("_a0=A_Alb _rah0=A_RAH", "_r0=_rah0", "ns_enable_ao=True ns_ao_select=200 ns_roughness_channel=2"))!;
        Assert.Equal(new SurfaceMap("A_RAH", 0), surface.Roughness);
        Assert.Equal(new SurfaceMap("A_RAH", 1), surface.Occlusion);
    }

    [Fact]
    public void ASelectOfAHundredNamesAParameter()
    {
        Surface surface = OotSurface.Read(Material(Plain, PlainAssigns, "ns_enable_metalness=True ns_albedo_select=111 ns_roughness_select=101 ns_metalness_select=100 ns_alpha_select=102",
            ("ns_param_color1", 0.1f, 0.2f, 0.3f, 1), ("ns_param_scalar0", 1, 0, 0, 0), ("ns_param_scalar1", 0.25f, 0, 0, 0), ("ns_param_scalar2", 0.5f, 0, 0, 0)))!;
        Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), surface.Colour);
        Assert.Equal((0.25f, 1f, 0.5f), (surface.RoughnessValue, surface.MetalValue, surface.OpacityValue));
        Assert.Null(surface.Albedo);
        Assert.Null(surface.Roughness);
    }

    // Link's tunic: a weave tiled over the second texture coordinates, with the garment's own folds on the first laid over it.
    [Fact]
    public void ASlotCarriesItsCoordinatesAndTilingAndASecondNormalMapIsDetail()
    {
        MaterialData material = Material("_a0=Weave_Alb _n0=Weave_Nrm _rgh0=Weave_Rgh _ao0=Weave_AO _n1=A_Nrm", "_r0=_rgh0 _m0=_ao0 _ao0=_n1",
            "ns_enable_normal_map=True ns_normal_map_select=201 ns_albedo_select=200 ns_texture0_texcoord=1 ns_texture1_texcoord=1 ns_texcoord1_mapping=1 ns_texcoord1_srt=0", ("ns_tex_mtx0", 7, 7, 0, 0));
        Surface surface = OotSurface.Read(material)!;
        Matrix3x2 sevenfold = TextureMatrix.Of(0, new Vector2(7, 7), 0, Vector2.Zero);
        Assert.Equal(new SurfaceMap("Weave_Alb", Uv: 1) { Transform = sevenfold }, surface.Albedo);
        Assert.Equal(new SurfaceMap("Weave_Nrm", Uv: 1) { Transform = sevenfold }, surface.Normal);
        Assert.Equal(new SurfaceMap("A_Nrm"), surface.DetailNormal);
    }

    [Fact]
    public void OfALayeredSurfaceOnlyTheFirstLayersNormalsAreRead()
    {
        MaterialData material = Material("_a0=A_Alb _n0=A_Nrm _rah0=A_RAH _a1=B_Alb _n1=B_Nrm", "_r0=_rah0 _m0=_a1 _ao0=_n1", "ns_enable_normal_map=True ns_normal_map_select=200 ns_albedo_select=200");
        Surface surface = OotSurface.Read(material)!;
        Assert.Equal(("A_Alb", "A_Nrm"), (surface.Albedo!.Texture, surface.Normal!.Texture));
        Assert.Null(surface.DetailNormal);
    }

    [Fact]
    public void AnEyeLaysItsIrisOverTheWhite()
    {
        MaterialData material = Material("_a0=Iris_Alb _a1=Sclera_Alb _gn3=Mask_Gn3", "_s0=_a1 _a1=_gn3", "ns_albedo_select=1000 o_special_material_behave=8",
            ("ns_param_scalar2", 1, 0, 0, 0), ("ns_param_scalar3", 2, 0, 0, 0));
        Surface surface = OotSurface.Read(material)!;
        Assert.Equal("Sclera_Alb", surface.Albedo!.Texture);
        Assert.Equal(new SurfaceMap("Iris_Alb") { Transform = new Matrix3x2(3, 0, 0, 3, -1, -1) }, surface.Overlay!.Map);
        Assert.Equal(new SurfaceMap("Mask_Gn3") { Transform = new Matrix3x2(2, 0, 0, 2, -0.5f, -0.5f) }, surface.Overlay.Mask);
    }

    // Brows keep the shape of their texture but take their colour from the parameters; the shadow over an eye is a shade through the channel it names.
    [Fact]
    public void HairAndShadeTakeNoColourFromATexture()
    {
        Surface brow = OotSurface.Read(Material("_a0=Brow_Alb", options: "ns_albedo_select=204 ns_alpha_select=204 o_special_material_behave=5",
            values: [("ns_param_color2", 0, 0.2f, 0.4f, 1), ("ns_param_color3", 0.2f, 0.4f, 0.6f, 1)]))!;
        Assert.Null(brow.Albedo);
        Assert.Equal(new Vector3(0.1f, 0.3f, 0.5f), brow.Colour!.Value, (a, b) => Vector3.Distance(a, b) < 0.001f);
        Assert.Equal(new SurfaceMap("Brow_Alb", 3), brow.Opacity);

        Surface shade = OotSurface.Read(Material("_a0=Shadow_Alb", options: "ns_albedo_select=1000 ns_alpha_select=200 ns_alpha_channel=0") with { Blend = MaterialBlend.Alpha })!;
        Assert.Equal((Vector3.Zero, 1f, MaterialBlend.Alpha), (shade.Colour!.Value, shade.MetalValue!.Value, shade.Blend));
        Assert.Equal(new SurfaceMap("Shadow_Alb", 0), shade.Opacity);
    }

    [Theory]
    [InlineData("1001", "A_Emm", "", true)]
    [InlineData("1000", "A_Emm", "", true)]
    [InlineData("1001", "A_Emc", "", true)]
    [InlineData("1000", "A_Emc", "", false)]
    [InlineData("1001", "A_Emc", "o_special_material_behave=6", false)]
    public void TheEnginesOwnGlowsTintTheirTexture(string code, string texture, string options, bool glows)
    {
        MaterialData material = Material($"_a0=A_Alb _em0={texture}", "_m0=_em0", $"ns_enable_emission=True ns_emission_select={code} {options}", ("ns_param_color0", 2, 0.5f, 0, 1), ("ns_emission_intensity", 7, 0, 0, 0));
        Assert.Equal(glows ? new SurfaceGlow(new SurfaceMap(texture), new Vector3(1, 0.5f, 0)) : null, OotSurface.Read(material)!.Glow);
    }

    [Theory]
    [InlineData("0.5", true)]
    [InlineData("0", false)]
    public void AGlowIsAsStrongAsTheMaterialSays(string strength, bool glows)
    {
        float value = float.Parse(strength, CultureInfo.InvariantCulture);
        MaterialData material = Material("_a0=A_Alb _e0=A_Emc", "_n0=_e0", "ns_enable_emission=True ns_emission_select=200", ("ns_emission_intensity", value, 0, 0, 0));
        Assert.Equal(glows ? new SurfaceGlow(new SurfaceMap("A_Emc"), new Vector3(value)) : null, OotSurface.Read(material)!.Glow);
    }

    [Fact]
    public void SkinScattersLightAndWhatHasAFuzzHasASheen()
    {
        MaterialData material = Material(Plain, PlainAssigns, "ns_enable_sss=True ns_enable_fuzz=True o_special_material_behave=4",
            ("ns_param_color0", 1, 0.1f, 0, 1), ("ns_fuzz_rim_power", 3, 0, 0, 0), ("ns_fuzz_abledo_scale", 2, 0, 0, 0));
        Surface surface = OotSurface.Read(material)!;
        Assert.Equal(new Vector3(1, 0.1f, 0), surface.Scatter);
        Assert.Equal(new SurfaceSheen(3, 2), surface.Sheen);
        Assert.Null(OotSurface.Read(Material(Plain, PlainAssigns))!.Scatter);
    }

    [Fact]
    public void AnotherShaderIsNotRead() => Assert.Null(OotSurface.Read(Material(Plain) with { ShaderArchive = "material" }));
}
