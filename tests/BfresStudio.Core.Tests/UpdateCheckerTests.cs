using System.Net;
using System.Text.Json;

namespace BfresStudio.Core.Tests;

public sealed class UpdateCheckerTests
{
    private static readonly Version Running = new(1, 2, 0, 0);

    private static string Release(string tag, string extra = "", string page = "https://github.com/x/releases/tag/v") => $$"""
        { "tag_name": "{{tag}}", "body": "## Changes\n- **Faster** [loading](https://example.com)", "html_url": "{{page}}", {{extra}}
          "assets": [
            { "name": "BfresStudio-9-linux-x64.tar.gz", "browser_download_url": "https://example.com/linux.tar.gz" },
            { "name": "BfresStudio-9-win-x64.zip", "browser_download_url": "https://example.com/windows.zip" }
          ] }
        """;

    private static Task<UpdateCheck> Check(string json, bool linux = false) => new UpdateChecker(ReleaseServer.Answering(json), Running, linux).CheckAsync();

    [Fact]
    public async Task ANewerReleaseIsOfferedWithTheDownloadForTheSystem()
    {
        UpdateInfo windows = (await Check(Release("v1.3.0"))).Update!;
        Assert.Equal(new Version(1, 3, 0, 0), windows.Version);
        Assert.Equal("https://example.com/windows.zip", windows.DownloadUrl);
        Assert.Equal("Changes\n- Faster loading", windows.Notes);
        Assert.Equal("https://example.com/linux.tar.gz", (await Check(Release("1.3"), true)).Update!.DownloadUrl);
    }

    [Fact]
    public async Task ALabelAfterTheNumberIsLeftOutWhenComparing()
    {
        Assert.Equal(new Version(1, 3, 0, 0), (await Check(Release("v1.3.0-alpha"))).Update!.Version);
        Assert.Null((await Check(Release("v1.2.0-alpha"))).Update);
    }

    [Theory]
    [InlineData("v1.2.0")]
    [InlineData("1.2")]
    [InlineData("v1.1.9")]
    [InlineData("nightly")]
    public async Task ARelaseThatIsNotNewerIsNotOffered(string tag)
    {
        UpdateCheck check = await Check(Release(tag));
        Assert.True(check.Published);
        Assert.Null(check.Update);
    }

    [Theory]
    [InlineData("\"draft\": true,")]
    [InlineData("\"prerelease\": true,")]
    public async Task DraftsAndPrereleasesAreLeftAlone(string flag) => Assert.Null((await Check(Release("v9.0.0", flag))).Update);

    [Fact]
    public async Task NoReleaseIsSaidApartFromBeingUpToDate()
    {
        UpdateCheck check = await new UpdateChecker(ReleaseServer.Answering("{}", HttpStatusCode.NotFound), Running, false).CheckAsync();
        Assert.False(check.Published);
        Assert.Null(check.Update);
    }

    [Fact]
    public async Task ARelaseWithNothingForTheSystemOffersItsPage()
    {
        UpdateInfo update = (await Check("""{ "tag_name": "v2.0.0", "html_url": "https://github.com/x", "assets": [] }""")).Update!;
        Assert.Null(update.DownloadUrl);
    }

    [Fact]
    public async Task AddressesThatAreNotSecureAreNotUsed()
    {
        Assert.Null((await Check(Release("v9.0.0", page: "http://example.com"))).Update);
        Assert.Null((await Check(Release("v9.0.0").Replace("https://example.com/windows.zip", "file:///windows.zip"))).Update!.DownloadUrl);
    }

    [Fact]
    public async Task AnAnswerThatCannotBeReadOrIsAnErrorThrows()
    {
        await Assert.ThrowsAsync<JsonException>(() => Check("<html>"));
        await Assert.ThrowsAsync<HttpRequestException>(() => new UpdateChecker(ReleaseServer.Answering("", HttpStatusCode.Forbidden), Running, false).CheckAsync());
    }

    [Fact]
    public void TheRunningVersionIsTheOneTheBuildWasGiven() => Assert.Matches(@"^\d+\.\d+\.\d+$", AppVersion.Text);
}
