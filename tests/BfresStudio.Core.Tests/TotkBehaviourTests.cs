using System.Numerics;
using static BfresStudio.Core.Tests.TotkMaterials;

namespace BfresStudio.Core.Tests;

public sealed class TotkBehaviourTests
{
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

    [Theory]
    [InlineData("o_material_behave=101", true)]
    [InlineData("o_material_behave=2", false)]
    public void SkinIsToldByItsBehaviour(string options, bool skin) => Assert.Equal(skin, TotkSurface.Read(Material("_a0=A_Alb", options: options))!.Skin);
}
