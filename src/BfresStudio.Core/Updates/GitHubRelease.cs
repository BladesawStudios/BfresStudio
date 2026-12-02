using System.Text.Json.Serialization;

namespace BfresStudio;

/// <summary>A file attached to a release.</summary>
/// <remarks>The names are those of GitHub's answer.</remarks>
public sealed record GitHubAsset(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("browser_download_url")] string? DownloadUrl);

/// <summary>What the studio reads of a release as GitHub describes it.</summary>
/// <remarks>The names are those of GitHub's answer; anything it leaves out is null or false. Its description is not read: the notes come from the changelog.</remarks>
public sealed record GitHubRelease(
    [property: JsonPropertyName("tag_name")] string? Tag,
    [property: JsonPropertyName("html_url")] string? PageUrl,
    [property: JsonPropertyName("draft")] bool Draft,
    [property: JsonPropertyName("prerelease")] bool Prerelease,
    [property: JsonPropertyName("assets")] IReadOnlyList<GitHubAsset>? Assets);
