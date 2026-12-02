using System.Net;
using System.Text.Json;

namespace BfresStudio;

/// <summary>A release newer than the running studio.</summary>
/// <remarks><see cref="DownloadUrl"/> is null when the release has no archive for this system, which leaves only its page.</remarks>
public sealed record UpdateInfo(Version Version, string Notes, string PageUrl, string? DownloadUrl);

/// <summary>What looking for an update found.</summary>
/// <remarks><see cref="Published"/> is false when there is no release to compare with, and <see cref="Update"/> is null when there is nothing newer.</remarks>
public sealed record UpdateCheck(bool Published, UpdateInfo? Update);

/// <summary>Asks GitHub for the studio's latest release and says whether it is newer than the running one.</summary>
/// <remarks>
/// Drafts and prereleases are left alone. A repository that cannot be seen answers like one with no release. A lookup that fails throws <see cref="HttpRequestException"/>, <see cref="OperationCanceledException"/>
/// or <see cref="JsonException"/>, and the caller says what that means.
/// </remarks>
public sealed class UpdateChecker(HttpClient http, Version current, bool linux)
{
    public const string LatestRelease = "https://api.github.com/repos/BladesawStudios/BfresStudio/releases/latest";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(12);

    public static HttpClient CreateClient()
    {
        HttpClient client = new() { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "BfresStudio");
        return client;
    }

    public async Task<UpdateCheck> CheckAsync(CancellationToken cancel = default)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(Patience);
        using HttpRequestMessage request = new(HttpMethod.Get, LatestRelease);
        request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
        using HttpResponseMessage response = await http.SendAsync(request, limit.Token);
        if (response.StatusCode == HttpStatusCode.NotFound) return new UpdateCheck(false, null);
        response.EnsureSuccessStatusCode();
        GitHubRelease? release = JsonSerializer.Deserialize<GitHubRelease>(await response.Content.ReadAsStringAsync(limit.Token));
        if (release is null || release.Draft || release.Prerelease) return new UpdateCheck(false, null);
        return new UpdateCheck(true, Newer(release) is { } update ? update with { Notes = await NotesAsync(release.Tag!, update.Version, limit.Token) } : null);
    }

    // The notes are the version's part of the changelog in the repository, at the release's tag. The release's own description is never read. Without them the update is still offered.
    private async Task<string> NotesAsync(string tag, Version version, CancellationToken cancel)
    {
        try
        {
            using HttpResponseMessage response = await http.GetAsync(ChangelogAt(tag), cancel);
            if (!response.IsSuccessStatusCode) return "";
            return ChangelogReader.Section(await response.Content.ReadAsStringAsync(cancel), version) ?? "";
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { return ""; }
    }

    public static string ChangelogAt(string tag) => $"https://raw.githubusercontent.com/BladesawStudios/BfresStudio/{Uri.EscapeDataString(tag)}/CHANGELOG.md";

    private UpdateInfo? Newer(GitHubRelease release)
    {
        if (!AppVersion.TryParse(release.Tag, out Version version) || version <= current || !Secure(release.PageUrl)) return null;
        string? download = release.Assets?.FirstOrDefault(a => ForThisSystem(a.Name ?? ""))?.DownloadUrl;
        return new UpdateInfo(version, "", release.PageUrl!, Secure(download) ? download : null);
    }

    // Releases carry a .zip for Windows and a .tar.gz named "linux" for Linux, which keeps executable bits.
    private bool ForThisSystem(string name)
    {
        bool forLinux = name.Contains("linux", StringComparison.OrdinalIgnoreCase);
        return linux ? forLinux && name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) : !forLinux && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Secure(string? url) => url?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true;
}
