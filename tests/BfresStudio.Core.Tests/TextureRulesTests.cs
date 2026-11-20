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

    // Each step of the quality slider moves an ASTC block one place along the ladder of block sizes, up for smaller blocks and down for larger, and stops at the ends.
    [Fact]
    public void QualityStepsMoveTheAstcBlock()
    {
        string Block(int steps) => TextureRules.Plan(TextureGame.Oot, "Rock_A_Alb", 1024, 1024, Plain, steps).Target.Family;
        string[] ladder = ["12x12", "10x10", "10x8", "8x8", "8x6", "8x5", "6x6", "6x5", "5x5", "5x4", "4x4"];
        string game = Block(0);
        Assert.StartsWith("ASTC_", game);
        int at = Array.IndexOf(ladder, game[5..]);
        Assert.True(at >= 0);
        Assert.Equal("ASTC_" + ladder[Math.Min(at + 1, ladder.Length - 1)], Block(1));
        Assert.Equal("ASTC_" + ladder[Math.Max(at - 1, 0)], Block(-1));
        Assert.Equal(Block(TextureQuality.Highest), Block(TextureQuality.Highest + 20));
        Assert.Equal(Block(TextureQuality.Lowest), Block(TextureQuality.Lowest - 20));
    }

    [Fact]
    public void LoweringTheQualityTurnsBc7ColourIntoBc1()
    {
        TexturePlan up = TextureRules.Plan(TextureGame.Totk, "Rock_A_Alb", 512, 512, Plain, 1);
        Assert.Equal("BC7", up.Target.Family);
        Assert.Equal("BC1", TextureRules.Plan(TextureGame.Totk, "Rock_A_Alb", 512, 512, Plain, -2).Target.Family);
    }

    [Fact]
    public void HighQualityRaisesBc1ToBc7AndLeavesOneChannelFormatsAlone()
    {
        Assert.Equal("BC7", TextureRules.Plan(TextureGame.Totk, "Rock_A_Alb", 512, 512, Plain, 1).Target.Family);
        Assert.Equal("BC4", TextureRules.Plan(TextureGame.Totk, "Rock_A_Mtl", 512, 512, Plain, 1).Target.Family);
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

    // The textures the games keep at one level are kept at one level; every other kind has the whole chain.
    [Theory]
    [InlineData(TextureGame.Oot, "RBake_Scene_BarinadeStage_G_1_0_d0_t0", 1)]
    [InlineData(TextureGame.Oot, "Dm_Symbol_Crystal_VATFluid_BtoU_02_Vfi", 1)]
    [InlineData(TextureGame.Oot, "Mt_Foo_Alb", 10)]
    [InlineData(TextureGame.Botw, "MergedGrudge_B-3_0_Slime_Nrm_L", 1)]
    [InlineData(TextureGame.Botw, "Moriblin_Alb", 10)]
    [InlineData(TextureGame.Totk, "Rock_A_Alb", 10)]
    public void TheGamesOneLevelTexturesKeepOneLevel(TextureGame game, string name, int mips)
    {
        Assert.Equal(mips, TextureRules.Plan(game, name, 512, 512, Plain).Mips);
    }

    // A format the studio cannot write (HDR, 16-bit, signed) is never planned: the nearest it can write stands in, and the levels the game keeps do not change.
    [Theory]
    [InlineData(TextureGame.Oot, "Mt_Foo_Hdr", "BC7")]
    [InlineData(TextureGame.Oot, "Mt_Foo_Dst", "BC5")]
    [InlineData(TextureGame.Oot, "Dm_Foo_Vpp", "RGBA8")]
    [InlineData(TextureGame.Oot, "Mt_Foo_Adult", "R8")]
    public void AFormatThatCannotBeWrittenIsReplacedByOneThatCan(TextureGame game, string name, string family)
    {
        TexturePlan plan = TextureRules.Plan(game, name, 256, 256, Plain);
        Assert.Equal(family, plan.Target.Family);
        Assert.True(TextureRules.IsMakeable(plan.Target.Family));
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
