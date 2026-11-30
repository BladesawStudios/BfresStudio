using BfShaderSharp.Lookup;

namespace BfresStudio.Import.Tests;

public sealed class ShaderChoiceFinderTests
{
    // Programs: the plain one; a masked one, which tests alpha; a fogged one; and a translucent one, compiled only with the second mode.
    private static ProgramVariants Variants()
    {
        LookupOption[] options =
        [
            new("gsys_renderstate", 0, 0b11, 0, 0, ["0", "1", "2", "3"]),
            new("gsys_alpha_test_enable", 0, 0b100, 2, 0, ["0", "1"]),
            new("o_fog", 0, 0b1000, 3, 0, ["0", "1"]),
            new("o_mode", 0, 0b10000, 4, 0, ["10", "20"]),
        ];
        uint[] rows = [0, 0b00101, 0b01000, 0b10010];
        byte[] keys = new byte[rows.Length * 4];
        Buffer.BlockCopy(rows, 0, keys, 0, keys.Length);
        return new ProgramVariants(options, keys, 1, 1, rows.Length);
    }

    private static MaterialData Material(string fog, string mode, string render = "opaque", string alpha = "false") => new("mat", "a", "s",
        [new("o_fog", fog), new("o_mode", mode), new("gsys_renderstate", "0"), new("o_drawn", "1")], [], 0, 2,
        RenderInfos: [new("gsys_render_state_mode", MaterialSettingKind.Text, [], [render]), new("gsys_alpha_test_enable", MaterialSettingKind.Text, [], [alpha])]);

    private static string[] Said(MaterialShaders shaders, string name, bool info = false) =>
        [.. shaders.Find(name, info)!.Alternatives.Select(a => string.Join(" ", a.Changes.Select(c => $"{c.Name}={c.Value}")))];

    [Fact]
    public void ARenderInfoOffersWhatThereIsAProgramForWithWhatMustComeAlong()
    {
        MaterialShaders shaders = ShaderChoiceFinder.Of(Variants(), Material("<Default Value>", "10"), writesDefault: true);
        Assert.Null(shaders.Note);
        Assert.Equal(["gsys_render_state_mode=mask gsys_alpha_test_enable=true", "gsys_render_state_mode=translucent o_mode=20"], Said(shaders, "gsys_render_state_mode", true));
        Assert.Equal(["gsys_alpha_test_enable=true gsys_render_state_mode=mask"], Said(shaders, "gsys_alpha_test_enable", true));
    }

    [Fact]
    public void AnOptionIsWrittenAsTheMaterialWritesItAndCanBeGivenTheDefaultBack()
    {
        MaterialShaders shaders = ShaderChoiceFinder.Of(Variants(), Material("<Default Value>", "10"), writesDefault: true);
        Assert.Equal("False", shaders.Find("o_fog", false)!.Default);
        Assert.Equal(["o_fog=True"], Said(shaders, "o_fog"));
        Assert.Equal(["o_mode=<Default Value>", "o_mode=20 gsys_render_state_mode=translucent"], Said(shaders, "o_mode"));
    }

    [Fact]
    public void AGameWithoutDefaultsWritesNumbersAndOffersNoDefault()
    {
        MaterialShaders shaders = ShaderChoiceFinder.Of(Variants(), Material("0", "10"), writesDefault: false);
        Assert.Equal(["o_fog=1"], Said(shaders, "o_fog"));
        Assert.Equal(["o_mode=20 gsys_render_state_mode=translucent"], Said(shaders, "o_mode"));
    }

    [Fact]
    public void AnOptionARenderInfoStandsForIsSetByItAndOneTheShaderDoesNotChooseByIsLeftOut()
    {
        MaterialShaders shaders = ShaderChoiceFinder.Of(Variants(), Material("False", "10"), writesDefault: true);
        Assert.Equal("gsys_render_state_mode", shaders.Find("gsys_renderstate", false)!.SetBy);
        Assert.Null(shaders.Find("o_drawn", false));
    }

    [Fact]
    public void AMaterialWithoutAnExactProgramIsLeftAsItIs()
    {
        MaterialShaders shaders = ShaderChoiceFinder.Of(Variants(), Material("True", "20"), writesDefault: true);
        Assert.NotNull(shaders.Note);
        Assert.Empty(shaders.Settings);
    }
}
