namespace BfresStudio.Shaded.King.Tests;

public sealed class PictureNamesTests
{
    private static ModelDocument Document(double rough)
    {
        MaterialData material = new("mat", "a", "s", [], [], 1, 0, Parameters: [new MaterialSetting("rough", MaterialSettingKind.Float, [rough], [])]);
        return new ModelDocument("m.bfres", "Switch", "10", [new ModelData("m", [], [material])], [], [], null, []);
    }

    [Fact]
    public void AParameterChangedSinceTheModelWasPreparedIsPartOfEveryPose()
    {
        PictureNames names = new();
        PreparedState prepared = PreparedState.Of(Document(1));
        Assert.Null(names.Posed(Document(1), prepared));
        names.Forget();
        Assert.Equal("rough", Assert.Single(names.Posed(Document(2), prepared)!.Values).Param);
    }

    [Fact]
    public void AShownDocumentGivesTheParametersInPlaceOfTheOpenedOne()
    {
        PictureNames names = new();
        PreparedState prepared = PreparedState.Of(Document(1));
        Assert.Null(names.Posed(Document(1), prepared));
        names.Preview(Document(2));
        Assert.Equal(BitConverter.SingleToUInt32Bits(2), Assert.Single(names.Posed(Document(1), prepared)!.Values).Bits);
        names.Preview(null);
        Assert.Null(names.Posed(Document(1), prepared));
    }

    [Fact]
    public void WhatIsHiddenIsNamed()
    {
        PictureNames names = new();
        names.Hide([0, 4]);
        int version = names.Version;
        names.Hide([4, 0]);
        Assert.Equal(version, names.Version);
        names.Hide([4]);
        Assert.NotEqual(version, names.Version);
        names.Hide([0]);
        Assert.Equal(["mat"], names.Hidden(Document(1), null));
    }
}
