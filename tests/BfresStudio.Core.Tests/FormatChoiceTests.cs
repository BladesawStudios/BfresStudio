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

    // What the shader reads stays where it read it when the format changes under a normal map or a mask.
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

    [Fact]
    public void PickingThePlansOwnFormatGivesThePlanBack()
    {
        TexturePlan start = Plan("BC1", "RGB1", TexturePacking.Colour, srgb: true);
        Assert.Same(start, FormatChoices.Apply(start, "Mt_A_Alb", start.Target, Painted));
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

    // After a format with only one colour space, the next pick goes back to the one the texture started in.
    [Fact]
    public void AOneSpaceFormatDoesNotMakeTheNextPickLinear()
    {
        StoredFormat start = new("BC1", true);
        Assert.True(FormatChoices.Pick(TextureGame.Oot, "BC7", new StoredFormat("BC4", false), start).Srgb);
    }
}
