namespace BfresStudio.Core.Tests;

public sealed class PreparedCoverageTests
{
    private static ModelDocument With(double scale, string word) => new("m.bfres", "Switch", "10", [new ModelData("m", [], [new MaterialData("mat", "a", "s", [], [], 1, 1,
        Parameters: [new MaterialSetting("p", MaterialSettingKind.Float, [scale], [])], RenderInfos: [new MaterialSetting("r", MaterialSettingKind.Text, [], [word])])])], [], [], null, []);

    [Fact]
    public void AChangedRenderInfoNeedsTheModelPreparedAgainAndAChangedParameterDoesNot()
    {
        PreparedCoverage before = PreparedCoverage.Of(With(1, "add"));
        Assert.True(before.Covers(PreparedCoverage.Of(With(1, "add"))));
        Assert.True(before.Covers(PreparedCoverage.Of(With(2, "add"))));
        Assert.False(before.Covers(PreparedCoverage.Of(With(1, "max"))));
    }

    [Fact]
    public void EveryModelOfTheFileIsCovered()
    {
        ModelDocument one = With(1, "add");
        ModelDocument two = one with { Models = [one.Models[0], With(1, "add").Models[0] with { Name = "n" }] };
        ModelDocument changed = two with { Models = [one.Models[0], With(1, "max").Models[0] with { Name = "n" }] };
        Assert.True(PreparedCoverage.Of(two).Covers(PreparedCoverage.Of(two)));
        Assert.False(PreparedCoverage.Of(two).Covers(PreparedCoverage.Of(changed)));
        Assert.False(PreparedCoverage.Of(one).Covers(PreparedCoverage.Of(two)));
    }
}
