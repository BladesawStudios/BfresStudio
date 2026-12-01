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
        Assert.Null(names.Posed(Document(1), prepared, 0));
        names.Forget();
        Assert.Equal("rough", Assert.Single(names.Posed(Document(2), prepared, 0)!.Values).Param);
    }

    [Fact]
    public void AShownDocumentGivesTheParametersInPlaceOfTheOpenedOne()
    {
        PictureNames names = new();
        PreparedState prepared = PreparedState.Of(Document(1));
        Assert.Null(names.Posed(Document(1), prepared, 0));
        names.Preview(Document(2));
        Assert.Equal(BitConverter.SingleToUInt32Bits(2), Assert.Single(names.Posed(Document(1), prepared, 0)!.Values).Bits);
        names.Preview(null);
        Assert.Null(names.Posed(Document(1), prepared, 0));
    }

    [Fact]
    public void WhatIsHiddenIsNamed()
    {
        PictureNames names = new();
        names.Hide([new(0, 0), new(0, 4)]);
        int version = names.Version;
        names.Hide([new(0, 4), new(0, 0)]);
        Assert.Equal(version, names.Version);
        names.Hide([new(0, 4)]);
        Assert.NotEqual(version, names.Version);
        names.Hide([new(0, 0)]);
        Assert.Equal(["mat"], names.Hidden(Document(1), null, 0));
    }

    [Fact]
    public void ModelsThatShareAMaterialNameAreHiddenAndWrittenEachOnItsOwn()
    {
        ModelDocument two = Document(1) with { Models = [Document(1).Models[0], Document(1).Models[0] with { Name = "other" }] };
        PictureNames names = new();
        names.Hide([new(1, 0)]);
        Assert.Empty(names.Hidden(two, null, 0));
        Assert.Equal(["mat"], names.Hidden(two, null, 1));
        PreparedState prepared = PreparedState.Of(two);
        names.Forget();
        ModelDocument changed = two with { Models = [two.Models[0], Document(2).Models[0] with { Name = "other" }] };
        Assert.Null(names.Posed(changed, prepared, 0));
        Assert.Single(names.Posed(changed, prepared, 1)!.Values);
    }
}
