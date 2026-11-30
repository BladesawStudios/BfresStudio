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
}
