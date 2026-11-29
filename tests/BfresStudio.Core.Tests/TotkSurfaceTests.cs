using System.Globalization;
using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class TotkSurfaceTests
{
    // The samplers and textures are given as "name=value" pairs.
    private static MaterialData Material(string textures, string assigns = "", string options = "")
    {
        static List<KeyValuePair<string, string>> Pairs(string text) =>
            [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=', 2)).Select(p => new KeyValuePair<string, string>(p[0], p[1]))];

        return new MaterialData("Mt", "material", "material", Pairs(options), [.. Pairs(textures).Select(p => new MaterialTexture(p.Key, p.Value))], 0, 0, SamplerAssigns: Pairs(assigns));
    }

    [Fact]
    public void ASpmGivesItsRedToTheShineAndItsGreenToTheMetal()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm _s0=A_Spm", "_a0=_a0 _s0=_s0 _n0=_n0",
            "o_metal_color=1 o_metal_channel=20 o_specmask_scaler=1 o_specular_channel=10"))!;
        Surface expected = new(new SurfaceMap("A_Alb"), new SurfaceMap("A_Nrm"), new SurfaceMap("A_Spm", 0), new SurfaceMap("A_Spm", 1), new SurfaceMap("A_Alb", 3));
        Assert.Equal(expected, surface);
    }

    [Fact]
    public void AnAlbedoPickedForAComputedColourIsLaidOnAsItsSlotIs()
    {
        MaterialData material = Material("_a0=A_Alb", options: "o_albedo_color=207 o_texture0_texcoord=1 o_texcoord1_srt=0") with { Params = [new("p_tex_srt0", new Vector4(2, 2, 0, 0))] };
        SurfaceMap? albedo = TotkSurface.Read(material)!.Albedo;
        Assert.Equal(new SurfaceMap("A_Alb", Uv: 1) { Transform = TextureMatrix.Of(0, new Vector2(2, 2), 0, Vector2.Zero) }, albedo);
    }

    // The yellow normal maps: the second slot is filled by the material's normal sampler, and its blue is the shine mask.
    [Fact]
    public void ANormalMapInTheSecondSlotCanHoldTheShineInItsBlue()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm", "_a0=_a0 _s0=_n0",
            "o_normal_color=1 o_specmask_scaler=1 o_specular_channel=30 o_metal_color=0 o_metal_channel=10"))!;
        Assert.Equal(new SurfaceMap("A_Nrm"), surface.Normal);
        Assert.Equal(new SurfaceMap("A_Nrm", 2), surface.Specular);
        Assert.Null(surface.Metal);
    }

    [Fact]
    public void AMetalTextureFeedsTheMetalFromItsSlot()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _mt0=A_Mtl", "_s0=_mt0", "o_metal_color=1 o_metal_channel=10"))!;
        Assert.Equal(new SurfaceMap("A_Mtl", 0), surface.Metal);
    }

    // With no options the normal map is the third slot, and nothing is shiny or metal.
    [Fact]
    public void UnsetOptionsTakeTheShadersDefaults()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm"))!;
        Assert.Equal(("A_Alb", "A_Nrm"), (surface.Albedo!.Texture, surface.Normal!.Texture));
        Assert.Null(surface.Specular);
        Assert.Null(surface.Metal);
        // An option the file leaves at its default says the same.
        MaterialData written = Material("_a0=A_Alb _n0=A_Nrm") with { Options = [new("o_normal_color", "<Default Value>"), new("o_metal_color", "<Default Value>")] };
        Assert.Equal(surface, TotkSurface.Read(written));
    }

    [Theory]
    [InlineData("False")]
    [InlineData("0")]
    public void ANormalMapThatIsTurnedOffIsLeftOut(string value) =>
        Assert.Null(TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm", options: $"o_enable_normalmap={value}"))!.Normal);

    [Fact]
    public void AValueTheShaderComputesFallsBackToTheUsualSampler()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _a1=B_Alb _n0=A_Nrm _s0=A_Spm _mt0=A_Mtl", options: "o_albedo_color=203 o_normal_color=201 o_specmask_scaler=400 o_metal_color=200"))!;
        Assert.Equal(("A_Alb", "A_Nrm"), (surface.Albedo!.Texture, surface.Normal!.Texture));
        Assert.Equal(new SurfaceMap("A_Spm", 0), surface.Specular);
        Assert.Equal(new SurfaceMap("A_Mtl", 0), surface.Metal);
    }

    [Fact]
    public void AComputedMetalKeptInAGreenIsReadFromTheSpm() =>
        Assert.Equal(new SurfaceMap("A_Spm", 1), TotkSurface.Read(Material("_a0=A_Alb _s0=A_Spm", options: "o_metal_color=203 o_metal_channel=20"))!.Metal);

    // Link's hood: the colour lies on the first texture coordinates, the normal map and the _Spm on the second.
    [Fact]
    public void ASlotOnTheSecondTextureCoordinatesSaysSo()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _n0=A_Nrm _s0=A_Spm", "_a0=_a0 _s0=_s0 _n0=_n0",
            "o_specmask_scaler=1 o_texture1_texcoord=1 o_texture2_texcoord=1"))!;
        Assert.Equal((0, 1, 1), (surface.Albedo!.Uv, surface.Normal!.Uv, surface.Specular!.Uv));
    }

    [Theory]
    [InlineData("402", null)]
    [InlineData("300", 3)]
    [InlineData("0", 3)]
    public void OpacityIsTheAlbedosAlphaUnlessTheMaterialIsOpaque(string code, int? channel)
    {
        SurfaceMap? opacity = TotkSurface.Read(Material("_a0=A_Alb", options: $"o_transparency_color={code}"))!.Opacity;
        Assert.Equal(channel is { } c ? new SurfaceMap("A_Alb", c) : null, opacity);
    }

    private static Vector3 Rgb(string text) =>
        text.Split(' ').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray() is [var r, var g, var b] ? new Vector3(r, g, b) : default;

    private static MaterialData With(MaterialData material, params (string Name, string Value)[] colours) =>
        material with { Params = [.. colours.Select(c => new KeyValuePair<string, Vector4>(c.Name, new Vector4(Rgb(c.Value), 1)))] };

    // Construct and Gleeok eyes: the value is computed, and what is glowing is the texture the material binds as _e0.
    [Theory]
    [InlineData("207", "0 1 0", "0 0 1", "0 1 0")]
    [InlineData("201", "1 1 1", "0 0 1", "0 0 1")]
    [InlineData("206", "0 1 0", "0 0 1", "0 0 3")]
    [InlineData("200", "4 2 0", "0 0 1", "4 2 0")]
    [InlineData("205", "4 2 0", "0 0 1", "3 1.5 0")]
    public void AComputedGlowTintsTheEmissionTexture(string code, string first, string second, string tint)
    {
        MaterialData material = With(Material("_a0=A_Alb _e0=A_Emm", "_n0=_e0", $"o_enable_emission=True o_emission_color={code}"), ("p_const_color0", first), ("p_const_color1", second));
        Assert.Equal(new SurfaceGlow(new SurfaceMap("A_Emm"), Rgb(tint)), TotkSurface.Read(material)!.Glow);
    }

    // Constructs keep a ring's strength in the second value, and everything with a mask for its glow in the first.
    [Theory]
    [InlineData("201", "", 2f)]
    [InlineData("202", "", 2f)]
    [InlineData("202", "o_material_behave=2", 5f)]
    [InlineData("207", "", 7f)]
    public void AGlowIsAsStrongAsTheValueItsFormulaUses(string code, string behave, float strength)
    {
        MaterialData material = With(Material("_a0=A_Alb _e0=A_Emm", options: $"o_enable_emission=True o_emission_color={code} {behave}"), ("p_const_color0", "1 0.5 0")) with
        {
            Params = [new("p_const_color0", new Vector4(1, 0.5f, 0, 1)), new("p_const_value0", new Vector4(2, 0, 0, 0)), new("p_const_value1", new Vector4(5, 0, 0, 0)), new("p_const_value2", new Vector4(7, 0, 0, 0))],
        };
        Assert.Equal(new Vector3(1, 0.5f, 0) * strength, TotkSurface.Read(material)!.Glow!.Tint);
    }

    [Fact]
    public void AnEmissionSamplerInTheFifthSlotMasksTheGlow()
    {
        SurfaceGlow glow = TotkSurface.Read(Material("_a0=A_Alb _e0=A_Emc _em0=A_Msk", "_t0=_em0", "o_enable_emission=True o_emission_color=201 o_texture4_texcoord=1"))!.Glow!;
        Assert.Equal(new SurfaceMap("A_Msk", Uv: 1), glow.Mask);
        Assert.Null(TotkSurface.Read(Material("_a0=A_Alb _e0=A_Emc _t0=A_Other", options: "o_enable_emission=True o_emission_color=201"))!.Glow!.Mask);
    }

    // Hair: the colour is the material's, and the picked texture is left to say what is see-through.
    [Fact]
    public void AConstantAlbedoIsTheMaterialsColourOfThatNumber()
    {
        Surface surface = TotkSurface.Read(With(Material("_a0=A_Alb", options: "o_albedo_color=101"), ("p_const_color1", "0.2 0.1 0")))!;
        Assert.Null(surface.Albedo);
        Assert.Equal(new Vector3(0.2f, 0.1f, 0), surface.Colour);
        Assert.Equal(new SurfaceMap("A_Alb", 3), surface.Opacity);
        Assert.Empty(surface.Dyes);
    }

    [Theory]
    [InlineData("o_material_behave=101 o_albedo_color=200", "", true)]
    [InlineData("o_albedo_color=200", "", true)]
    [InlineData("o_material_behave=101 o_albedo_color=200", "_e0=A_AO", true)]
    [InlineData("o_albedo_color=200", "_e0=A_Msk", false)]
    [InlineData("o_material_behave=101 o_albedo_color=200", "_t0=A_Red", false)]
    [InlineData("o_material_behave=101 o_albedo_color=202", "", false)]
    [InlineData("", "", false)]
    public void SkinTakesTheMaterialsSecondColourWhereItsFormulaDoes(string options, string mask, bool dyed)
    {
        Surface surface = TotkSurface.Read(With(Material($"_a0=A_Alb {mask}", options: options), ("p_const_color1", "0.1 0.05 0.01")))!;
        Assert.Equal(dyed ? [new SurfaceDye(new Vector3(0.1f, 0.05f, 0.01f))] : [], surface.Dyes);
    }

    [Fact]
    public void AFaceLaysItsOtherColoursOverItsSkinWhereItsMasksSay()
    {
        MaterialData face = With(Material("_a0=A_Alb _e0=A_AO _t0=A_Msk0 _a1=A_Msk1", options: "o_material_behave=101 o_albedo_color=203"),
            ("p_const_color1", "0.3 0.2 0.1"), ("p_const_color2", "0.2 0 0"), ("p_const_color3", "0.1 0.1 0.1"));
        Assert.Equal([new SurfaceDye(new Vector3(0.3f, 0.2f, 0.1f)), new SurfaceDye(new Vector3(0.2f, 0, 0), new SurfaceMap("A_Msk0")), new SurfaceDye(new Vector3(0.1f), new SurfaceMap("A_Msk1"))],
            TotkSurface.Read(face)!.Dyes);
    }

    [Theory]
    [InlineData("201", "", 1)]
    [InlineData("202", "", 2)]
    [InlineData("203", "", 3)]
    [InlineData("203", "o_enable_emission=True", 0)]
    public void AGarmentIsDyedByAsManyColoursAsItsValueIsPast200(string code, string emits, int dyes)
    {
        MaterialData garment = With(Material("_a0=A_Alb _e0=A_Msk0 _t0=A_Msk1 _a1=A_Msk2", options: $"o_albedo_color={code} {emits}"),
            ("p_const_color1", "1 0 0"), ("p_const_color2", "0 1 0"), ("p_const_color3", "0 0 1"));
        Assert.Equal(Enumerable.Range(0, dyes).Select(i => $"A_Msk{i}"), TotkSurface.Read(garment)!.Dyes.Select(d => d.Mask!.Texture));
    }

    // Colours are set while the game plays; until then they are white, and some hold glow strengths instead.
    [Theory]
    [InlineData("1 1 1")]
    [InlineData("447 451 1")]
    public void AColourThatIsWhiteOrBrighterDyesNothing(string colour) =>
        Assert.Empty(TotkSurface.Read(With(Material("_a0=A_Alb _e0=A_Msk", options: "o_albedo_color=201"), ("p_const_color1", colour)))!.Dyes);

    // A sword whose blade lights up while the game plays: the strength rests at zero.
    [Theory]
    [InlineData("201", 0f, false)]
    [InlineData("201", 4f, true)]
    [InlineData("207", 0f, true)]
    public void AGlowWhoseStrengthIsZeroIsDark(string code, float strength, bool glows)
    {
        MaterialData material = Material("_a0=A_Alb _e0=A_Emm", options: $"o_enable_emission=True o_emission_color={code}") with { Params = [new("p_const_value0", new Vector4(strength, 0, 0, 0))] };
        Assert.Equal(glows, TotkSurface.Read(material)!.Glow is not null);
    }

    // Eyelashes bind a glow texture that their own two values leave unlit.
    [Theory]
    [InlineData(101, 0f, 0f, false)]
    [InlineData(100, 0f, 0f, false)]
    [InlineData(101, 1f, 0f, true)]
    [InlineData(101, 0f, 1f, true)]
    [InlineData(2, 0f, 0f, true)]
    public void SkinAndHairAreDarkWhileTheirOwnTwoValuesAreZero(int behave, float fifth, float seventh, bool glows)
    {
        MaterialData material = Material("_a0=A_Alb _e0=A_Emm", options: $"o_enable_emission=True o_emission_color=201 o_material_behave={behave}") with
        {
            Params = [new("p_const_value0", new Vector4(1, 0, 0, 0)), new("p_const_value5", new Vector4(fifth, 0, 0, 0)), new("p_const_value7", new Vector4(seventh, 0, 0, 0))],
        };
        Assert.Equal(glows, TotkSurface.Read(material)!.Glow is not null);
    }

    [Fact]
    public void AGlowNamedByASlotIsThatTextureAsItIs() =>
        Assert.Equal(new SurfaceGlow(new SurfaceMap("A_Alb"), Vector3.One), TotkSurface.Read(Material("_a0=A_Alb _e0=A_Emm", options: "o_enable_emission=1"))!.Glow);

    [Theory]
    [InlineData("_a0=A_Alb _e0=A_Emm", "o_emission_color=202")]
    [InlineData("_a0=A_Alb", "o_enable_emission=True o_emission_color=202")]
    public void NothingGlowsWithoutEmissionTurnedOnAndATextureForIt(string textures, string options) =>
        Assert.Null(TotkSurface.Read(Material(textures, options: options))!.Glow);

    [Theory]
    [InlineData("o_specular_hair=1 o_texcoord_toon_spec_srt=3", 0)]
    [InlineData("o_specular_hair=1 o_texcoord_toon_spec_srt=3 o_texcoord_toon_spec_mapping=1", 1)]
    [InlineData("o_specular_hair=1 o_texcoord_toon_spec_srt=3 o_texcoord_toon_spec_mapping=20", null)]
    [InlineData("o_specular_hair=402 o_texcoord_toon_spec_srt=3", null)]
    public void TheShineHasAGrainWhereItsCoordinatesAreTheShapesOwn(string options, int? uv)
    {
        MaterialData material = Material("_a0=A_Alb", options: options) with { Params = [new("p_tex_srt3", new Vector4(180, 90, 0.25f, 0))], Turns = [new("p_tex_srt3", 0.5f)] };
        float start = 180 * (0.5f - 0.5f * MathF.Cos(0.5f) - 0.5f * MathF.Sin(0.5f) - 0.25f);
        Assert.Equal(uv is { } set ? new SurfaceGrain(set, 180, 0.5f, start) : null, TotkSurface.Read(material)!.Grain);
    }

    // A person's eye has two spots, an animal's one.
    [Theory]
    [InlineData("200", 4f, true)]
    [InlineData("0", 2f, false)]
    public void AnEyeCatchesTheLightInTheSpotsItsValuesSay(string albedo, float strength, bool two)
    {
        MaterialData material = Material("_a0=A_Alb", options: $"o_material_behave=104 o_texcoord_toon_spec_mapping=20 o_texcoord_toon_spec_srt=3 o_albedo_color={albedo}") with
        {
            Params = [new("p_tex_srt3", new Vector4(-9, -8, 0, 0)), .. Enumerable.Range(0, 5).Select(i => new KeyValuePair<string, Vector4>($"p_const_value{i}", new Vector4(i, 0, 0, 0)))],
            Turns = [new("p_tex_srt3", 3)],
        };
        SurfaceGlint expected = new(new Vector2(-9, -8), 3, strength, new SurfaceSpot(0, 1), two ? new SurfaceSpot(2, 3) : null);
        Assert.Equal(expected, TotkSurface.Read(material)!.Glint);
    }

    [Theory]
    [InlineData("o_material_behave=1 o_metal_color=3", true)]
    [InlineData("o_material_behave=1 o_metal_color=0", false)]
    [InlineData("o_material_behave=101 o_metal_color=3", false)]
    public void AMaterialThatBehavesAsMetalIsMetalAllOver(string options, bool all)
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _s0=A_Spm", options: options))!;
        Assert.Equal((all, (SurfaceMap?)null), (surface.AllMetal, surface.Metal));
    }

    [Theory]
    [InlineData("o_material_behave=100", true)]
    [InlineData("o_material_behave=2", false)]
    public void HairIsToldByItsBehaviour(string options, bool hair) => Assert.Equal(hair, TotkSurface.Read(Material("_a0=A_Alb", options: options))!.Hair);

    [Theory]
    [InlineData("o_material_behave=104", true)]
    [InlineData("o_material_behave=2", false)]
    public void AnEyeballIsToldByItsBehaviour(string options, bool eyeball) => Assert.Equal(eyeball, TotkSurface.Read(Material("_a0=A_Alb", options: options))!.Eyeball);

    [Theory]
    [InlineData("o_chara_size=3", 2f)]
    [InlineData("o_chara_size=2", 1f)]
    [InlineData("o_material_behave=2", 1f)]
    public void TheShineReachesFurtherTheLargerTheCharacterSize(string options, float reach) => Assert.Equal(reach, TotkSurface.Read(Material("_a0=A_Alb", options: options))!.ShineReach);

    // Occlusion is read only where it is turned on and comes from a slot.
    [Theory]
    [InlineData("o_enable_ao=1 o_ao_color=4", true)]
    [InlineData("o_ao_color=4", false)]
    [InlineData("o_enable_ao=1 o_ao_color=300", false)]
    public void OcclusionIsTheSlotTheMaterialNamesWithItTurnedOn(string options, bool read)
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb _t0=A_AO", options: options))!;
        Assert.Equal(read ? new SurfaceMap("A_AO") : null, surface.Occlusion);
    }

    [Theory]
    [InlineData("o_material_behave=101", true)]
    [InlineData("o_material_behave=2", false)]
    public void SkinIsToldByItsBehaviour(string options, bool skin) => Assert.Equal(skin, TotkSurface.Read(Material("_a0=A_Alb", options: options))!.Skin);

    [Fact]
    public void AGlowingSurfaceThatShowsWhatIsBehindItOnlyAddsItsGlow()
    {
        Surface surface = TotkSurface.Read(Material("_a0=A_Alb", options: "o_albedo_color=400 o_enable_emission=1 o_emission_color=0"))!;
        Assert.Equal((null, Vector3.Zero, MaterialBlend.Additive), (surface.Albedo, surface.Colour, surface.Blend));
        Assert.Equal("A_Alb", surface.Glow!.Map.Texture);
    }

    [Fact]
    public void APlaceholderTextureAndAnotherShaderAreNotRead()
    {
        Assert.Null(TotkSurface.Read(Material("_a0=A_Alb _n0=dummy"))!.Normal);
        Assert.Null(TotkSurface.Read(Material("_a0=A_Alb") with { ShaderArchive = "terrain" }));
        Assert.Null(GameSurfaces.Read(TextureGame.Oot, Material("_a0=A_Alb")));
        Assert.Null(GameSurfaces.Read(null, Material("_a0=A_Alb")));
    }
}
