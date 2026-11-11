namespace BfresStudio.Core.Tests;

public sealed class TextureRulesTests
{
    private static readonly PictureTraits Plain = new(false, false, false);

    [Theory]
    [InlineData("Moriblin_Middle_Apron_Alb", "Alb", "Moriblin")]
    [InlineData("Rock_A_Nrm.1", "Nrm", "Rock")]
    [InlineData("Abstract01", "?", "Abstract01")]
    [InlineData("Mt_Skin_Body_Rgh", "Rgh", "Mt")]
    public void RoleAndPrefixComeFromTheName(string name, string role, string prefix)
    {
        Assert.Equal(role, TextureName.Role(name));
        Assert.Equal(prefix, TextureName.Prefix(name));
    }

    [Fact]
    public void TheGamesOwnChoicesAreFollowed()
    {
        Assert.Equal(new StoredFormat("BC4", false), TextureRules.Choose(TextureGame.Totk, "Foo_Bar_Mtl", 512, 512));
        Assert.Equal(new StoredFormat("BC4", false), TextureRules.Choose(TextureGame.Oot, "Mt_Foo_Rgh", 512, 512));
        Assert.Equal("ASTC_5x5", TextureRules.Choose(TextureGame.Oot, "Mt_Foo_Nrm", 768, 768).Family);
        Assert.Equal("RA01", TextureRules.Swizzle(TextureGame.Oot, "Mt_Foo_Nrm", "ASTC_5x5"));
        Assert.Equal("BC5", TextureRules.Choose(TextureGame.Totk, "Npc_Hero_Nrm", 256, 256).Family);
    }

    [Fact]
    public void AlphaTakesAColourOutOfBc1AndAPlainColourStaysInTheGamesFormat()
    {
        TexturePlan plain = TextureRules.Plan(TextureGame.Totk, "Rock_A_Alb", 512, 512, Plain);
        Assert.Equal("BC1", plain.Target.Family);
        TexturePlan alpha = TextureRules.Plan(TextureGame.Totk, "Rock_A_Alb", 512, 512, Plain with { HasAlpha = true });
        Assert.Equal("BC3", alpha.Target.Family);
        Assert.True(alpha.Target.Srgb);
        Assert.Equal("RGBA", alpha.Swizzle);
    }

    [Fact]
    public void HighQualityRaisesBc1ToBc7AndLeavesOneChannelFormatsAlone()
    {
        Assert.Equal("BC7", TextureRules.Plan(TextureGame.Totk, "Rock_A_Alb", 512, 512, Plain, TextureQuality.High).Target.Family);
        Assert.Equal("BC4", TextureRules.Plan(TextureGame.Totk, "Rock_A_Mtl", 512, 512, Plain, TextureQuality.High).Target.Family);
    }

    [Fact]
    public void ANameThatSaysNothingIsDecidedByThePicture()
    {
        Assert.Equal("BC4", TextureRules.Plan(TextureGame.Totk, "Abstract01", 128, 128, Plain with { IsGrey = true }).Target.Family);
        Assert.Equal("BC5", TextureRules.Plan(TextureGame.Totk, "Abstract02", 128, 128, Plain with { LooksLikeNormalMap = true }).Target.Family);
        Assert.Equal("BC3", TextureRules.Plan(TextureGame.Totk, "Abstract03", 128, 128, Plain with { HasAlpha = true }).Target.Family);
    }

    [Fact]
    public void SizeIsCappedAndTheMipChainIsComplete()
    {
        TexturePlan big = TextureRules.Plan(TextureGame.Totk, "Rock_A_Alb", 4096, 2048, Plain);
        Assert.Equal((2048, 1024), (big.Width, big.Height));
        Assert.Equal(12, big.Mips);
        Assert.Equal(1, TextureRules.MipCount(new StoredFormat("R16", false), 640, 640));
    }

    [Fact]
    public void PackingFollowsTheSlot()
    {
        Assert.Equal(TexturePacking.Luminance, TextureRules.Plan(TextureGame.Totk, "Rock_A_Mtl", 64, 64, Plain).Packing);
        Assert.Equal(TexturePacking.NormalXY, TextureRules.Plan(TextureGame.Totk, "Npc_Hero_Nrm", 64, 64, Plain).Packing);
        Assert.Equal(TexturePacking.NormalXA, TextureRules.Plan(TextureGame.Oot, "Mt_Foo_Nrm", 768, 768, Plain).Packing);
        Assert.Equal(TexturePacking.Colour, TextureRules.Plan(TextureGame.Totk, "Rock_A_Alb", 64, 64, Plain).Packing);
    }
}

public sealed class GameProfileTests
{
    private static ModelDocument Doc(string platform, string path) => new(path, platform, "1", [], []);

    [Fact]
    public void TheGameIsDetectedFromThePlatformAndPath()
    {
        Assert.Equal(TextureGame.Oot, GameProfiles.Detect(Doc("Switch2", "C:/x/Model/a.bfres.zs")));
        Assert.Equal(TextureGame.Totk, GameProfiles.Detect(Doc("Switch", "C:/x/Model/a.bfres.mc")));
        Assert.Equal(TextureGame.Totk, GameProfiles.Detect(Doc("Switch", "C:/x/a.bfres")));
        Assert.Null(GameProfiles.Detect(Doc("WiiU", "C:/x/a.bfres")));
    }

    [Fact]
    public void ThePreferenceOverridesDetection()
    {
        StudioState state = new();
        state.Open(Doc("Switch2", "a.bfres"));
        Assert.Equal(TextureGame.Oot, state.Game);
        state.Settings.GameOverride = TextureGame.Totk;
        Assert.Equal(TextureGame.Totk, state.Game);
    }
}
