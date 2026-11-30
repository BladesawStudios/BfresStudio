namespace BfresStudio.Core.Tests;

public sealed class MaterialShadersTests
{
    [Fact]
    public void AnAlternativeSaysHowManyOtherSettingsComeWithItAndWhich()
    {
        ShaderAlternative alone = new("mask", [new SettingChange("gsys_render_state_mode", true, "mask")]);
        ShaderAlternative both = alone with { Changes = [.. alone.Changes, new SettingChange("gsys_alpha_test_enable", true, "true")] };
        ShaderSetting setting = new("gsys_render_state_mode", true, [alone, both]);
        Assert.Equal(("mask", ""), (setting.Label(alone), alone.Others));
        Assert.Equal(("mask   (+1)", "gsys_alpha_test_enable = true"), (setting.Label(both), both.Others));
    }

    [Fact]
    public void AValueLeftAtTheDefaultSaysWhatThatIs()
    {
        ShaderSetting known = new("o_fog", false, [], Default: "False"), unknown = known with { Default = null };
        Assert.Equal("Default (False)", known.Shown(ShaderSetting.LeftAtDefault));
        Assert.Equal("Default", unknown.Shown(ShaderSetting.LeftAtDefault));
        Assert.Equal("True", known.Shown("True"));
    }

    [Fact]
    public void ASettingIsFoundByNameAndByWhetherItIsRenderInfo()
    {
        MaterialShaders shaders = new(null, [new ShaderSetting("gsys_pass", true, []), new ShaderSetting("gsys_pass", false, [], SetBy: "gsys_pass")]);
        Assert.Null(shaders.Find("gsys_pass", true)!.SetBy);
        Assert.Equal("gsys_pass", shaders.Find("gsys_pass", false)!.SetBy);
        Assert.Null(shaders.Find("missing", false));
        Assert.Equal(("why", 0), (MaterialShaders.Locked("why").Note, MaterialShaders.Locked("why").Settings.Count));
    }
}
