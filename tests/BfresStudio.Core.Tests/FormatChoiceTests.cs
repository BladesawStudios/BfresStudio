namespace BfresStudio.Core.Tests;

public sealed class FormatChoiceTests
{
    private static readonly PictureTraits Painted = new(false, false, false), Grey = new(false, true, false), Bumps = new(false, false, true);

    private static TexturePlan Plan(string family, string swizzle, TexturePacking packing, bool srgb = false) => new(new StoredFormat(family, srgb), swizzle, 64, 64, 7, packing, "");

    [Theory]
    [InlineData("BC1", "RGB1", TexturePacking.Colour, "BC7", "RGB1", TexturePacking.Colour)]
    [InlineData("BC1", "RGB1", TexturePacking.Colour, "BC4", "RRR1", TexturePacking.Luminance)]
    [InlineData("BC1", "RGB1", TexturePacking.Colour, "BC5", "RG11", TexturePacking.NormalXY)]
    [InlineData("BC7", "RGBA", TexturePacking.Colour, "BC1", "RGB1", TexturePacking.Colour)]
    [InlineData("BC7", "RGBA", TexturePacking.Colour, "ASTC_6x6", "RGBA", TexturePacking.Colour)]
    public void AColourPlanKeepsWhatThePickedFormatHasRoomFor(string family, string swizzle, TexturePacking packing, string picked, string expected, TexturePacking packed)
    {
        TexturePlan plan = FormatChoices.Apply(Plan(family, swizzle, packing), "Mt_A_Alb", new StoredFormat(picked, false), Painted);
        Assert.Equal((picked, expected, packed), (plan.Target.Family, plan.Swizzle, plan.Packing));
    }

    [Theory]
    [InlineData("BC5", "RG11", TexturePacking.NormalXY, "BC7", "RG11", TexturePacking.NormalXY)]
    [InlineData("BC5", "RG11", TexturePacking.NormalXY, "ASTC_5x5", "RG11", TexturePacking.NormalXY)]
    [InlineData("ASTC_5x5", "RA01", TexturePacking.NormalXA, "BC7", "RA01", TexturePacking.NormalXA)]
    [InlineData("ASTC_5x5", "RA01", TexturePacking.NormalXA, "BC5", "RG01", TexturePacking.NormalXY)]
    [InlineData("ASTC_5x5", "RA01", TexturePacking.NormalXA, "BC1", "RG01", TexturePacking.NormalXY)]
    public void ANormalMapKeepsItsXAndY(string family, string swizzle, TexturePacking packing, string picked, string expected, TexturePacking packed)
    {
        TexturePlan plan = FormatChoices.Apply(Plan(family, swizzle, packing), "Mt_A_Nrm", new StoredFormat(picked, false), Bumps);
        Assert.Equal((expected, packed), (plan.Swizzle, plan.Packing));
    }

    [Fact]
    public void AMaskStaysOneChannelButAColourCutDownToOneGetsItsColourBack()
    {
        TexturePlan start = Plan("BC4", "RRR1", TexturePacking.Luminance);
        Assert.Equal("RRR1", FormatChoices.Apply(start, "Mt_A_Rgh", new StoredFormat("BC7", false), Grey).Swizzle);
        TexturePlan colour = FormatChoices.Apply(start, "Mt_A_Rgh", new StoredFormat("BC7", false), Painted);
        Assert.Equal(("RGB1", TexturePacking.Colour), (colour.Swizzle, colour.Packing));
        Assert.Equal("RGBA", FormatChoices.Apply(start, "Mt_A_Rgh", new StoredFormat("BC7", false), Painted with { HasAlpha = true }).Swizzle);
    }

    [Theory]
    [InlineData("BC4", "RRRR", true)]
    [InlineData("BC4", "RGB1", false)]
    [InlineData("BC5", "RRRG", true)]
    [InlineData("BC5", "RA01", false)]
    [InlineData("BC1", "RGBA", true)]
    [InlineData("BC7", "BGRA", true)]
    public void AMappingNeedsTheChannelsItReads(string family, string swizzle, bool fits) => Assert.Equal(fits, FormatChoices.Fits(family, swizzle));

    [Fact]
    public void AMappingPickedByHandRemembersTheLayoutItsLookCameFrom()
    {
        TexturePlan start = Plan("BC1", "RGB1", TexturePacking.Colour);
        TexturePlan mapped = FormatChoices.Map(start, "Mt_A_Alb", start.Target, "BGR1", Painted);
        Assert.Equal(("BGR1", TexturePacking.Custom), (mapped.Swizzle, mapped.Packing));
        Assert.Equal(new StoredLayout(start.Target, "RGB1"), mapped.From);
        Assert.Same(start, FormatChoices.Map(start, "Mt_A_Alb", start.Target, "RGB1", Painted));
    }

    [Fact]
    public void AFormatChangeKeepsAPickedMappingWhereItsChannelsExist()
    {
        TexturePlan start = Plan("BC1", "RGB1", TexturePacking.Colour);
        TexturePlan mapped = FormatChoices.Map(start, "Mt_A_Alb", start.Target, "BGR1", Painted);
        TexturePlan kept = FormatChoices.Reformat(start, mapped, "Mt_A_Alb", new StoredFormat("BC7", false), Painted);
        Assert.Equal(("BC7", "BGR1"), (kept.Target.Family, kept.Swizzle));
        TexturePlan cut = FormatChoices.Reformat(start, mapped, "Mt_A_Alb", new StoredFormat("BC4", false), Painted);
        Assert.Equal(("RRR1", null), (cut.Swizzle, cut.From));
    }

    [Fact]
    public void PickingThePlansOwnFormatGivesThePlanBack()
    {
        TexturePlan start = Plan("BC1", "RGB1", TexturePacking.Colour, srgb: true);
        Assert.Same(start, FormatChoices.Apply(start, "Mt_A_Alb", start.Target, Painted));
    }

    [Fact]
    public void AReplacementKeepsTheFormatOfTheTextureItReplaces()
    {
        TexturePlan rules = Plan("BC1", "RGB1", TexturePacking.Colour, srgb: true);
        TexturePlan kept = FormatChoices.Keep(rules, new StoredLayout(new StoredFormat("BC5", false), "RG11"), TextureGame.Botw, "Mt_A_Nrm", Bumps);
        Assert.Equal(("BC5", "RG11", TexturePacking.NormalXY, 7), (kept.Target.Family, kept.Swizzle, kept.Packing, kept.Mips));
    }

    [Fact]
    public void AOneChannelReplacementKeepsWhereItIsRead()
    {
        TexturePlan kept = FormatChoices.Keep(Plan("BC4", "RRR1", TexturePacking.Luminance), new StoredLayout(new StoredFormat("BC4", false), "111R"), TextureGame.Totk, "Mt_A_Msk", Grey);
        Assert.Equal(("111R", TexturePacking.Luminance), (kept.Swizzle, kept.Packing));
    }

    [Theory]
    [InlineData("BC5")]
    [InlineData("RG8")]
    public void AGreyAndAlphaReplacementStaysOne(string family)
    {
        TexturePlan kept = FormatChoices.Keep(Plan("BC1", "RGB1", TexturePacking.Colour), new StoredLayout(new StoredFormat(family, false), "RRRG"), TextureGame.Oot, "Mt_A_Alb", Grey);
        Assert.Equal((family, "RRRG", TexturePacking.LuminanceAlpha), (kept.Target.Family, kept.Swizzle, kept.Packing));
    }

    // Impossible formats and selectors fall back on the rules.
    [Theory]
    [InlineData("BC6H", "RGB1", false)]
    [InlineData("BC7", "RGB1", true)]
    [InlineData("BC7", "0011", false)]
    [InlineData("BC4", "1111", false)]
    public void AReplacementThatCannotKeepTheFormatFollowsTheRules(string family, string swizzle, bool srgb)
    {
        TexturePlan rules = Plan("BC1", "RGB1", TexturePacking.Colour);
        Assert.Same(rules, FormatChoices.Keep(rules, new StoredLayout(new StoredFormat(family, srgb), swizzle), TextureGame.Totk, "Mt_A_Alb", Painted));
        Assert.Same(rules, FormatChoices.Keep(rules, null, TextureGame.Totk, "Mt_A_Alb", Painted));
    }

    [Theory]
    [InlineData("BC7", "GGG1", TexturePacking.Custom)]
    [InlineData("BC5", "GR11", TexturePacking.Custom)]
    [InlineData("BC7", "BGRA", TexturePacking.Custom)]
    public void AReplacementKeepsAMappingPickedByHand(string family, string swizzle, TexturePacking packing)
    {
        TexturePlan kept = FormatChoices.Keep(Plan("BC1", "RGB1", TexturePacking.Colour), new StoredLayout(new StoredFormat(family, false), swizzle), TextureGame.Totk, "Mt_A_Alb", Painted);
        Assert.Equal((family, swizzle, packing), (kept.Target.Family, kept.Swizzle, kept.Packing));
        Assert.Null(kept.From);
    }

    [Theory]
    [InlineData(TextureGame.Totk, "BC3", false, false, true)]
    [InlineData(TextureGame.Totk, "BC7", true, true, false)]
    [InlineData(TextureGame.Totk, "ASTC_8x5", true, true, true)]
    [InlineData(TextureGame.Oot, "BC4", true, true, false)]
    [InlineData(TextureGame.Oot, "BC7", true, true, true)]
    [InlineData(TextureGame.Oot, "BC7", false, false, false)]
    public void APickedFamilyKeepsTheColourSpaceWhereTheFilesCanHoldIt(TextureGame game, string family, bool current, bool start, bool expected)
    {
        StoredFormat picked = FormatChoices.Pick(game, family, new StoredFormat("BC1", current), new StoredFormat("BC1", start));
        Assert.Equal(new StoredFormat(family, expected), picked);
    }

    [Fact]
    public void AOneSpaceFormatDoesNotMakeTheNextPickLinear()
    {
        StoredFormat start = new("BC1", true);
        Assert.True(FormatChoices.Pick(TextureGame.Oot, "BC7", new StoredFormat("BC4", false), start).Srgb);
    }
}
