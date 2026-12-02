using System.Net;
using System.Text.Json;

namespace BfresStudio.Core.Tests;

public sealed class UpdateCheckerTests
{
    private static readonly Version Running = new(1, 2, 0, 0);

    private static string Release(string tag, string extra = "", string page = "https://github.com/x/releases/tag/v") => $$"""
        { "tag_name": "{{tag}}", "body": "THE RELEASE PAGE'S OWN TEXT, WHICH IS NOT READ", "html_url": "{{page}}", {{extra}}
          "assets": [
            { "name": "BfresStudio-9-linux-x64.tar.gz", "browser_download_url": "https://example.com/linux.tar.gz" },
            { "name": "BfresStudio-9-win-x64.zip", "browser_download_url": "https://example.com/windows.zip" }
          ] }
        """;

    private const string Changelog = "# Changelog\n\n## [1.3.0]\n\n- **Faster** [loading](https://example.com)\n\n## [1.2.0]\n\n- Older\n";

    private static Task<UpdateCheck> Check(string json, bool linux = false) => new UpdateChecker(ReleaseServer.Answering(json, changelog: Changelog), Running, linux).CheckAsync();

    [Fact]
    public async Task ANewerReleaseIsOfferedWithTheDownloadForTheSystem()
    {
        UpdateInfo windows = (await Check(Release("v1.3.0"))).Update!;
        Assert.Equal(new Version(1, 3, 0, 0), windows.Version);
        Assert.Equal("https://example.com/windows.zip", windows.DownloadUrl);
        Assert.Equal("- **Faster** [loading](https://example.com)", windows.Notes);
        Assert.Equal("https://example.com/linux.tar.gz", (await Check(Release("1.3"), true)).Update!.DownloadUrl);
    }

    [Fact]
    public async Task TheNotesComeFromTheChangelogAtTheReleasesTagAndNotFromTheReleasePage()
    {
        ReleaseServer server = new(HttpStatusCode.OK, System.Text.Encoding.UTF8.GetBytes(Release("v1.3.0")), Changelog);
        UpdateInfo update = (await new UpdateChecker(new HttpClient(server), Running, false).CheckAsync()).Update!;
        Assert.DoesNotContain("RELEASE PAGE", update.Notes);
        Assert.Equal(new Uri(UpdateChecker.ChangelogAt("v1.3.0")), server.Requests[^1]);
        Assert.Contains("/v1.3.0/CHANGELOG.md", server.Requests[^1].ToString());
    }

    [Fact]
    public async Task AChangelogThatCannotBeReadLeavesTheUpdateWithoutNotes()
    {
        UpdateInfo missing = (await new UpdateChecker(ReleaseServer.Answering(Release("v1.3.0")), Running, false).CheckAsync()).Update!;
        Assert.Equal("", missing.Notes);
        Assert.NotNull(missing.DownloadUrl);
        UpdateInfo other = (await new UpdateChecker(ReleaseServer.Answering(Release("v1.3.0"), changelog: "## [9.9.9]\n- Other"), Running, false).CheckAsync()).Update!;
        Assert.Equal("", other.Notes);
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
